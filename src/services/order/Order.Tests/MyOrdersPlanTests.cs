using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Order.Api.Ordering;
using Order.Api.Persistence;
using static Order.Tests.OrderApi;

namespace Order.Tests;

public sealed class MyOrdersPlanTests(ContainersFixture containers)
{
    private const int Customers = 3;
    private const int OrdersPerCustomer = 20_000;
    private const int MaxBlocksPerPage = 1200;
    private static readonly Guid Me = Guid.Parse("00000000-0000-0000-0000-000000000001");

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task DeepPagesAreOneIndexedCommandAndCostAboutTheSameAsTheFirst()
    {
        var database = await containers.Postgres.CreateDatabaseAsync(Cancellation);
        var recorder = new CommandRecorder();
        await using var app = await OrderApp.StartAsync(
            containers,
            database,
            testServices: services => services.ConfigureDbContext<OrderDbContext>(options => options.AddInterceptors(recorder)));
        await app.WaitUntilMigratedAsync();
        await SeedAsync(app);

        var page = await ListAsync(app, "?size=100");
        for (var i = 0; i < 4; i++)
        {
            page = await ListAsync(app, $"?size=100&after={page.GetProperty("nextCursor").GetString()}");
        }

        var deep = page.GetProperty("nextCursor").GetString();
        var costs = new List<long>();
        foreach (var query in new[] { "", $"?after={deep}" })
        {
            recorder.Clear();
            await ListAsync(app, query);
            var command = Assert.Single(recorder.Commands, c => c.Text.Contains("FROM orders", StringComparison.Ordinal));
            var (plan, blocks) = await ExplainAsync(database, command);
            var detail = $"{blocks} blocks{Environment.NewLine}{command.Text}{Environment.NewLine}{plan}";
            Assert.False(plan.Contains("Seq Scan", StringComparison.Ordinal), detail);
            Assert.Contains(OrderDbContext.OrderCustomerIndex, plan, StringComparison.Ordinal);
            Assert.True(blocks <= MaxBlocksPerPage, detail);
            costs.Add(blocks);
        }

        Assert.True(costs[1] <= (costs[0] * 2) + 50, $"first page {costs[0]} blocks, deep page {costs[1]} blocks");
    }

    private static async Task SeedAsync(OrderApp app)
    {
        const string Customer = "('00000000-0000-0000-0000-' || lpad((i % @customers + 1)::text, 12, '0'))::uuid";
        const string Id = "('00000000-0000-7000-8000-' || lpad(i::text, 12, '0'))::uuid";
        foreach (var tenant in new[] { Tenant, "globex" })
        {
            await app.ExecuteAsync(
                TimeSpan.FromMinutes(5),
                "INSERT INTO orders (\"TenantId\", \"Id\", \"Number\", \"CustomerId\", \"CustomerEmail\", \"NormalizedCustomerEmail\", \"StatusId\", \"Currency\", \"Total\", \"IdempotencyKey\", \"PlacedAt\") " +
                $"SELECT @tenant, {Id}, 1000 + i, {Customer}, 'c@acme.test', 'C@ACME.TEST', @status, 'EUR', 10, gen_random_uuid(), timestamptz '2026-01-01' + i * interval '1 minute' " +
                "FROM generate_series(1, @count) i",
                ("tenant", tenant), ("customers", Customers), ("status", OrderStatuses.ConfirmedValue.Id), ("count", Customers * OrdersPerCustomer));
            await app.ExecuteAsync(
                TimeSpan.FromMinutes(5),
                "INSERT INTO order_lines (\"TenantId\", \"OrderId\", \"LineNumber\", \"ProductId\", \"Sku\", \"Name\", \"UnitPrice\", \"Quantity\", \"LineTotal\") " +
                $"SELECT @tenant, {Id}, 1, gen_random_uuid(), 'A-1', 'Lamp', 10, 1, 10 FROM generate_series(1, @count) i",
                ("tenant", tenant), ("count", Customers * OrdersPerCustomer));
        }

        await app.ExecuteAsync(TimeSpan.FromMinutes(5), "VACUUM ANALYZE orders, order_lines");
    }

    private static async Task<JsonElement> ListAsync(OrderApp app, string query)
    {
        var response = await SendAsCustomerAsync(app, HttpMethod.Get, Me, "/my/orders" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await JsonAsync(response);
    }

    private static async Task<(string Plan, long Blocks)> ExplainAsync(string database, RecordedCommand command)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync(Cancellation);
        var json = await ExplainAsync(connection, "EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) ", command);
        var top = JsonDocument.Parse(json).RootElement[0].GetProperty("Plan");
        var blocks = top.GetProperty("Shared Hit Blocks").GetInt64() + top.GetProperty("Shared Read Blocks").GetInt64();
        return (await ExplainAsync(connection, "EXPLAIN (ANALYZE, BUFFERS) ", command), blocks);
    }

    private static async Task<string> ExplainAsync(NpgsqlConnection connection, string prefix, RecordedCommand command)
    {
        await using var explain = new NpgsqlCommand(prefix + command.Text, connection);
        foreach (var (name, value) in command.Parameters)
        {
            explain.Parameters.Add(new NpgsqlParameter(name, value));
        }

        var lines = new List<string>();
        await using var reader = await explain.ExecuteReaderAsync(Cancellation);
        while (await reader.ReadAsync(Cancellation))
        {
            lines.Add(reader.GetString(0));
        }

        return string.Join('\n', lines);
    }
}
