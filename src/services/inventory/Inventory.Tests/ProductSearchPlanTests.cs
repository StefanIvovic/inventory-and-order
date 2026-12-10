using System.Net;
using System.Text.Json;
using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class ProductSearchPlanTests(ContainersFixture containers)
{
    private const int Products = 100_000;
    private const int OtherTenantProducts = 10_000;
    private const int NameStep = 7_919;
    private const int NameModulus = 100_003;
    private const int MaxBlocksPerPage = 400;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("")]
    [InlineData("?q=S-01")]
    [InlineData("?q=name%201")]
    public async Task DeepPagesAreOneCommandAndCostAboutTheSameAsTheFirst(string filters)
    {
        await using var big = await BigListAsync();
        var deep = await big.CursorAtAsync(filters);

        var first = await big.CostAsync(filters);
        var later = await big.CostAsync(Append(filters, $"after={deep}"));

        Assert.True(later <= (first * 2) + 20, $"first page {first} blocks, deep page {later} blocks");
    }

    [Theory]
    [InlineData("?q=s-099999")]
    [InlineData("?q=name%2099999")]
    [InlineData("?q=nothing")]
    public async Task ARareOrMissingMatchUsesTheIndexes(string filters)
    {
        await using var big = await BigListAsync();

        await big.CostAsync(filters);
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
        var user = await StaffAsync(app);
        await SeedAsync(app, Tenant, Products);
        await SeedAsync(app, "globex", OtherTenantProducts);
        await app.ExecuteAsync(TimeSpan.FromMinutes(5), "VACUUM ANALYZE product_copies");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(app, HttpMethod.Get, user, "/products")).StatusCode);
        return new BigList(app, user, recorder);
    }

    private static Task SeedAsync(InventoryApp app, string tenant, int products) =>
        app.ExecuteAsync(
            TimeSpan.FromMinutes(5),
            "INSERT INTO product_copies (\"TenantId\", \"ProductId\", \"Sku\", \"NormalizedSku\", \"Name\", \"NormalizedName\", \"IsActive\", \"Version\") " +
            "SELECT @tenant, gen_random_uuid(), 's-' || lpad(i::text, 6, '0'), 'S-' || lpad(i::text, 6, '0'), 'Name ' || n, 'NAME ' || n, i % 10 <> 0, 1 " +
            "FROM (SELECT i, i::bigint * @step % @modulus AS n FROM generate_series(1, @count) i) numbers",
            ("tenant", tenant), ("count", products), ("step", NameStep), ("modulus", NameModulus));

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

    private sealed record BigList(InventoryApp App, Guid User, CommandRecorder Recorder) : IAsyncDisposable
    {
        public async Task<long> CostAsync(string query)
        {
            Recorder.Clear();
            var response = await SendAsync(App, HttpMethod.Get, User, "/products" + query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var command = Assert.Single(Recorder.Commands, c => c.Text.Contains("FROM product_copies", StringComparison.Ordinal));
            var (plan, blocks) = await ExplainAsync(App.Database, command);
            var detail = $"{blocks} blocks{Environment.NewLine}{command.Text}{Environment.NewLine}{plan}";
            TestContext.Current.TestOutputHelper?.WriteLine(detail);
            Assert.False(plan.Contains("Seq Scan on product_copies", StringComparison.Ordinal), detail);
            Assert.True(blocks <= MaxBlocksPerPage, detail);
            return blocks;
        }

        public async Task<string> CursorAtAsync(string query)
        {
            var page = await JsonAsync(await SendAsync(App, HttpMethod.Get, User, "/products" + Append(query, "size=100")));
            for (var i = 0; i < 9; i++)
            {
                page = await JsonAsync(await SendAsync(App, HttpMethod.Get, User, "/products" + Append(query, $"size=100&after={page.GetProperty("nextCursor").GetString()}")));
            }

            return page.GetProperty("nextCursor").GetString()!;
        }

        public ValueTask DisposeAsync() => App.DisposeAsync();
    }
}
