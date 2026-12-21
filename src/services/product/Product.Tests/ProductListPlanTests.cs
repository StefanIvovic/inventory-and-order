using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Product.Api.Persistence;
using static Product.Tests.CatalogApi;

namespace Product.Tests;

public sealed class ProductListPlanTests(ContainersFixture containers)
{
    private const int Products = 100_000;
    private const int OtherTenantProducts = 10_000;
    private const int MaxBlocksPerPage = 300;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("")]
    [InlineData("?status=all")]
    [InlineData("?q=P-01")]
    [InlineData("?q=name%201")]
    public async Task DeepPagesAreOneCommandAndCostAboutTheSameAsTheFirst(string filters)
    {
        await using var big = await BigCatalogAsync();
        var deep = await big.CursorAtAsync(filters);

        var costs = new List<long>();
        foreach (var query in new[] { filters, Append(filters, $"after={deep}") })
        {
            big.Recorder.Clear();
            var response = await SendAsync(big.App, HttpMethod.Get, big.Admin, "/products" + query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var command = Assert.Single(big.Recorder.Commands, c => c.Text.Contains("FROM products", StringComparison.Ordinal));
            var (plan, blocks) = await ExplainAsync(big.App.Database, command);
            var detail = $"{blocks} blocks{Environment.NewLine}{command.Text}{Environment.NewLine}{plan}";
            Assert.False(plan.Contains("Seq Scan on products", StringComparison.Ordinal), detail);
            Assert.True(blocks <= MaxBlocksPerPage, detail);
            costs.Add(blocks);
        }

        Assert.True(costs[1] <= (costs[0] * 2) + 20, $"first page {costs[0]} blocks, deep page {costs[1]} blocks");
    }

    [Theory]
    [InlineData("")]
    [InlineData("?q=P-01")]
    public async Task DeepCatalogPagesReadOnlyProductsInStock(string filters)
    {
        await using var big = await BigCatalogAsync();
        var deep = await big.CursorAtAsync("/catalog/products", filters);

        foreach (var query in new[] { filters, Append(filters, $"after={deep}") })
        {
            big.Recorder.Clear();
            var response = await SendAsCustomerAsync(big.App, HttpMethod.Get, Guid.NewGuid(), "/catalog/products" + query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var command = Assert.Single(big.Recorder.Commands, c => c.Text.Contains("FROM products", StringComparison.Ordinal));
            var (plan, blocks) = await ExplainAsync(big.App.Database, command);
            var detail = $"{blocks} blocks{Environment.NewLine}{command.Text}{Environment.NewLine}{plan}";
            Assert.True(plan.Contains(ProductDbContext.ProductAvailableIndex, StringComparison.Ordinal), detail);
            Assert.True(blocks <= MaxBlocksPerPage, detail);
        }
    }

    private static string Append(string query, string part) => query.Length == 0 ? "?" + part : query + "&" + part;

    private async Task<BigCatalog> BigCatalogAsync()
    {
        var database = await containers.Postgres.CreateDatabaseAsync(Cancellation);
        var recorder = new CommandRecorder();
        var app = await ProductApp.StartAsync(
            containers,
            database,
            testServices: services => services.ConfigureDbContext<ProductDbContext>(options => options.AddInterceptors(recorder)));
        await app.WaitUntilMigratedAsync();
        var admin = await AdminAsync(app);
        await AdminAsync(app, "globex");
        await SeedAsync(app, Tenant, Products);
        await SeedAsync(app, "globex", OtherTenantProducts);
        await app.ExecuteAsync(TimeSpan.FromMinutes(5), "VACUUM ANALYZE products");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(app, HttpMethod.Get, admin, "/products")).StatusCode);
        return new BigCatalog(app, admin, recorder);
    }

    private static async Task SeedAsync(ProductApp app, string tenant, int count) =>
        await app.ExecuteAsync(
            TimeSpan.FromMinutes(5),
            $"INSERT INTO products (\"Id\", \"TenantId\", \"Sku\", \"NormalizedSku\", \"Name\", \"NormalizedName\", \"Description\", \"Currency\", \"Price\", \"StatusId\", \"Available\", \"StockVersion\", \"CreatedAt\", \"UpdatedAt\") " +
            $"SELECT gen_random_uuid(), @tenant, 'p-' || lpad(i::text, 6, '0'), 'P-' || lpad(i::text, 6, '0'), 'Name ' || i, 'NAME ' || i, NULL, 'EUR', 1, {CatalogData.ActiveStatus}, CASE WHEN i % 10 = 0 THEN 3 ELSE 0 END, 1, now(), now() " +
            "FROM generate_series(1, @count) i",
            ("tenant", tenant), ("count", count));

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

    private sealed record BigCatalog(ProductApp App, Guid Admin, CommandRecorder Recorder) : IAsyncDisposable
    {
        public Task<string> CursorAtAsync(string query) => CursorAtAsync("/products", query);

        public async Task<string> CursorAtAsync(string path, string query)
        {
            var page = await JsonAsync(await SendAsync(App, HttpMethod.Get, Admin, path + Append(query, "size=100")));
            for (var i = 0; i < 40 && page.GetProperty("nextCursor").GetString() is { } cursor; i++)
            {
                var next = await JsonAsync(await SendAsync(App, HttpMethod.Get, Admin, path + Append(query, $"size=100&after={cursor}")));
                if (next.GetProperty("nextCursor").ValueKind == JsonValueKind.Null)
                {
                    break;
                }

                page = next;
            }

            return page.GetProperty("nextCursor").GetString()!;
        }

        public ValueTask DisposeAsync() => App.DisposeAsync();
    }
}

public sealed record RecordedCommand(string Text, IReadOnlyList<(string Name, object Value)> Parameters);

internal sealed class CommandRecorder : DbCommandInterceptor
{
    private readonly ConcurrentQueue<RecordedCommand> commands = new();

    public IReadOnlyList<RecordedCommand> Commands => [.. commands.Where(c => !c.Text.Contains("__EFMigrationsHistory", StringComparison.Ordinal))];

    public void Clear() => commands.Clear();

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        commands.Enqueue(new RecordedCommand(
            command.CommandText,
            [.. command.Parameters.Cast<DbParameter>().Select(p => (p.ParameterName, p.Value ?? DBNull.Value))]));
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
