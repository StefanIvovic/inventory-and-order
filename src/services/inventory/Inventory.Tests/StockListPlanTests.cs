using System.Net;
using System.Text.Json;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class StockListPlanTests(ContainersFixture containers)
{
    private const int Products = 25_000;
    private const int OtherTenantProducts = 2_500;
    private const int WarehousesPerTenant = 4;
    private const int MaxBlocksPerPage = 400;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("")]
    [InlineData("?warehouseId={warehouse}")]
    [InlineData("?q=S-01")]
    [InlineData("?q=name%201")]
    public async Task DeepPagesAreOneCommandAndCostAboutTheSameAsTheFirst(string template)
    {
        await using var big = await BigListAsync();
        var filters = template.Replace("{warehouse}", big.Warehouse.ToString(), StringComparison.Ordinal);
        var deep = await big.CursorAtAsync(filters);

        var costs = new List<long>();
        foreach (var query in new[] { filters, Append(filters, $"after={deep}") })
        {
            big.Recorder.Clear();
            var response = await SendAsync(big.App, HttpMethod.Get, big.Manager, "/stock" + query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var command = Assert.Single(big.Recorder.Commands, c => c.Text.Contains("FROM stock_levels", StringComparison.Ordinal));
            var (plan, blocks) = await ExplainAsync(big.App.Database, command);
            var detail = $"{blocks} blocks{Environment.NewLine}{command.Text}{Environment.NewLine}{plan}";
            Assert.False(plan.Contains("Seq Scan on stock_levels", StringComparison.Ordinal), detail);
            Assert.True(blocks <= MaxBlocksPerPage, detail);
            costs.Add(blocks);
        }

        Assert.True(costs[1] <= (costs[0] * 2) + 20, $"first page {costs[0]} blocks, deep page {costs[1]} blocks");
    }

    private static string Append(string query, string part) => query.Length == 0 ? "?" + part : query + "&" + part;

    private async Task<BigList> BigListAsync()
    {
        var database = await containers.Postgres.CreateDatabaseAsync(Cancellation);
        var recorder = new CommandRecorder();
        var app = await InventoryApp.StartAsync(
            containers,
            database,
            testServices: services => services.ConfigureDbContext<InventoryDbContext>(options => options.AddInterceptors(recorder)));
        await app.WaitUntilMigratedAsync();
        var manager = await StaffAsync(app);
        await SeedAsync(app, Tenant, Products);
        await SeedAsync(app, "globex", OtherTenantProducts);
        await app.ExecuteAsync(TimeSpan.FromMinutes(5), "VACUUM ANALYZE product_copies, warehouses, stock_levels");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(app, HttpMethod.Get, manager, "/stock")).StatusCode);
        var warehouse = await app.ScalarAsync<Guid>("SELECT \"Id\" FROM warehouses WHERE \"TenantId\" = @tenant AND \"Code\" = 'w-2'", ("tenant", Tenant));
        return new BigList(app, manager, warehouse, recorder);
    }

    private static async Task SeedAsync(InventoryApp app, string tenant, int products)
    {
        await app.ExecuteAsync(
            TimeSpan.FromMinutes(5),
            "INSERT INTO product_copies (\"TenantId\", \"ProductId\", \"Sku\", \"NormalizedSku\", \"Name\", \"NormalizedName\", \"IsActive\", \"Version\") " +
            "SELECT @tenant, gen_random_uuid(), 's-' || lpad(i::text, 6, '0'), 'S-' || lpad(i::text, 6, '0'), 'Name ' || i, 'NAME ' || i, true, 1 " +
            "FROM generate_series(1, @count) i",
            ("tenant", tenant), ("count", products));
        await app.ExecuteAsync(
            "INSERT INTO warehouses (\"Id\", \"TenantId\", \"Code\", \"NormalizedCode\", \"Name\", \"NormalizedName\", \"Address\", \"StatusId\", \"CreatedAt\", \"UpdatedAt\") " +
            "SELECT gen_random_uuid(), @tenant, 'w-' || i, 'W-' || i, 'Warehouse ' || i, 'WAREHOUSE ' || i, 'Somewhere 1', @status, now(), now() " +
            "FROM generate_series(1, @count) i",
            ("tenant", tenant), ("count", WarehousesPerTenant), ("status", WarehouseStatuses.ActiveValue.Id));
        await app.ExecuteAsync(
            TimeSpan.FromMinutes(5),
            "INSERT INTO stock_levels (\"TenantId\", \"ProductId\", \"WarehouseId\", \"NormalizedSku\", \"NormalizedWarehouseCode\", \"OnHand\", \"UpdatedAt\") " +
            "SELECT p.\"TenantId\", p.\"ProductId\", w.\"Id\", p.\"NormalizedSku\", w.\"NormalizedCode\", 1, now() " +
            "FROM product_copies p JOIN warehouses w ON w.\"TenantId\" = p.\"TenantId\" WHERE p.\"TenantId\" = @tenant",
            ("tenant", tenant));
    }

    private static async Task<(string Plan, long Blocks)> ExplainAsync(string database, RecordedCommand command)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync(Cancellation);
        var plan = await ExplainAsync(connection, "EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) ", command);
        var top = JsonDocument.Parse(plan).RootElement[0].GetProperty("Plan");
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

    private sealed record BigList(InventoryApp App, Guid Manager, Guid Warehouse, CommandRecorder Recorder) : IAsyncDisposable
    {
        public async Task<string> CursorAtAsync(string query)
        {
            var page = await JsonAsync(await SendAsync(App, HttpMethod.Get, Manager, "/stock" + Append(query, "size=100")));
            for (var i = 0; i < 9; i++)
            {
                page = await JsonAsync(await SendAsync(App, HttpMethod.Get, Manager, "/stock" + Append(query, $"size=100&after={page.GetProperty("nextCursor").GetString()}")));
            }

            return page.GetProperty("nextCursor").GetString()!;
        }

        public ValueTask DisposeAsync() => App.DisposeAsync();
    }
}
