using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Order.Api.Authorization;
using Order.Api.Ordering;
using Order.Api.Persistence;
using static Order.Tests.OrderApi;

namespace Order.Tests;

public sealed class StaffOrdersPlanTests(ContainersFixture containers)
{
    private const int OrdersPerShop = 60_000;
    private const int MaxBlocksPerPage = 1200;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("", OrderDbContext.OrderPlacedIndex)]
    [InlineData("status=confirmed", OrderDbContext.OrderStatusIndex)]
    [InlineData("q=u-00012", "ix_orders_")]
    [InlineData("q=u-000123", "ix_orders_")]
    [InlineData("q=u-00012&status=confirmed", "ix_orders_")]
    [InlineData("q=u-000123&status=all", "ix_orders_")]
    public async Task DeepPagesAreOneIndexedCommandAndCostAboutTheSameAsTheFirst(string filters, string index)
    {
        var database = await containers.Postgres.CreateDatabaseAsync(Cancellation);
        var recorder = new CommandRecorder();
        await using var app = await OrderApp.StartAsync(
            containers,
            database,
            testServices: services => services.ConfigureDbContext<OrderDbContext>(options => options.AddInterceptors(recorder)));
        await app.WaitUntilMigratedAsync();
        var viewer = await StaffAsync(app, OrderRoles.Viewer);
        await SeedAsync(app);

        var page = await ListAsync(app, viewer, Append(filters, "size=10"));
        for (var i = 0; i < 4; i++)
        {
            page = await ListAsync(app, viewer, Append(filters, $"size=10&after={page.GetProperty("nextCursor").GetString()}"));
        }

        var deep = page.GetProperty("nextCursor").GetString();
        var costs = new List<long>();
        foreach (var query in new[] { filters.Length == 0 ? "" : "?" + filters, Append(filters, $"after={deep}") })
        {
            recorder.Clear();
            await ListAsync(app, viewer, query);
            var command = Assert.Single(recorder.Commands, c => c.Text.Contains("ORDER BY", StringComparison.Ordinal) && c.Text.Contains("FROM orders", StringComparison.Ordinal));
            var (plan, blocks) = await QueryPlans.ExplainAsync(database, command);
            var detail = $"{blocks} blocks{Environment.NewLine}{command.Text}{Environment.NewLine}{plan}";
            Assert.False(plan.Contains("Seq Scan", StringComparison.Ordinal), detail);
            Assert.True(plan.Contains(index, StringComparison.Ordinal), detail);
            Assert.True(blocks <= MaxBlocksPerPage, detail);
            costs.Add(blocks);
        }

        Assert.True(costs[1] <= (costs[0] * 2) + 50, $"first page {costs[0]} blocks, deep page {costs[1]} blocks");
    }

    [Fact]
    public async Task ANumberSearchReadsOneRowThroughTheNumberIndex()
    {
        var database = await containers.Postgres.CreateDatabaseAsync(Cancellation);
        var recorder = new CommandRecorder();
        await using var app = await OrderApp.StartAsync(
            containers,
            database,
            testServices: services => services.ConfigureDbContext<OrderDbContext>(options => options.AddInterceptors(recorder)));
        await app.WaitUntilMigratedAsync();
        var viewer = await StaffAsync(app, OrderRoles.Viewer);
        await SeedAsync(app);

        recorder.Clear();
        var page = await ListAsync(app, viewer, "?q=%2331000");
        var command = Assert.Single(recorder.Commands, c => c.Text.Contains("ORDER BY", StringComparison.Ordinal) && c.Text.Contains("FROM orders", StringComparison.Ordinal));
        var (plan, blocks) = await QueryPlans.ExplainAsync(database, command);

        Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.True(plan.Contains(OrderDbContext.OrderNumberIndex, StringComparison.Ordinal), plan);
        Assert.True(blocks <= 20, $"{blocks} blocks{Environment.NewLine}{plan}");
    }

    private static string Append(string query, string part) => "?" + (query.Length == 0 ? part : query + "&" + part);

    private static async Task SeedAsync(OrderApp app)
    {
        const string Id = "('00000000-0000-7000-8000-' || lpad(i::text, 12, '0'))::uuid";
        const string Email = "'u-' || lpad((i % 1000)::text, 6, '0') || '@acme.test'";
        foreach (var tenant in new[] { Tenant, "globex" })
        {
            await app.ExecuteAsync(
                TimeSpan.FromMinutes(5),
                "INSERT INTO orders (\"TenantId\", \"Id\", \"Number\", \"CustomerId\", \"CustomerEmail\", \"NormalizedCustomerEmail\", \"StatusId\", \"Currency\", \"Total\", \"IdempotencyKey\", \"PlacedAt\") " +
                $"SELECT @tenant, {Id}, 1000 + i, gen_random_uuid(), {Email}, upper({Email}), " +
                "CASE i % 4 WHEN 0 THEN @waiting WHEN 1 THEN @confirmed WHEN 2 THEN @rejected ELSE @cancelled END, " +
                "'EUR', 10, gen_random_uuid(), timestamptz '2026-01-01' + i * interval '1 minute' FROM generate_series(1, @count) i",
                ("tenant", tenant), ("count", OrdersPerShop),
                ("waiting", OrderStatuses.WaitingForStockValue.Id), ("confirmed", OrderStatuses.ConfirmedValue.Id),
                ("rejected", OrderStatuses.RejectedValue.Id), ("cancelled", OrderStatuses.CancelledValue.Id));
            await app.ExecuteAsync(
                TimeSpan.FromMinutes(5),
                "INSERT INTO order_lines (\"TenantId\", \"OrderId\", \"LineNumber\", \"ProductId\", \"Sku\", \"Name\", \"UnitPrice\", \"Quantity\", \"LineTotal\") " +
                $"SELECT @tenant, {Id}, 1, gen_random_uuid(), 'A-1', 'Lamp', 10, 1, 10 FROM generate_series(1, @count) i",
                ("tenant", tenant), ("count", OrdersPerShop));
        }

        await app.ExecuteAsync(TimeSpan.FromMinutes(5), "VACUUM ANALYZE orders, order_lines");
    }

    private static async Task<JsonElement> ListAsync(OrderApp app, Guid viewer, string query)
    {
        var response = await SendAsync(app, HttpMethod.Get, viewer, "/orders" + query);
        var body = await response.Content.ReadAsStringAsync(Cancellation);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.Clone();
    }
}
