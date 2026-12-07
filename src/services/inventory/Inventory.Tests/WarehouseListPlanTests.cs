using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class WarehouseListPlanTests(ContainersFixture containers)
{
    private const int Warehouses = 100_000;
    private const int OtherTenantWarehouses = 10_000;
    private const int MaxBlocksPerPage = 300;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("")]
    [InlineData("?status=all")]
    [InlineData("?q=W-01")]
    [InlineData("?q=name%201")]
    public async Task DeepPagesAreOneCommandAndCostAboutTheSameAsTheFirst(string filters)
    {
        await using var big = await BigListAsync();
        var deep = await big.CursorAtAsync(filters);

        var costs = new List<long>();
        foreach (var query in new[] { filters, Append(filters, $"after={deep}") })
        {
            big.Recorder.Clear();
            var response = await SendAsync(big.App, HttpMethod.Get, big.Manager, "/warehouses" + query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var command = Assert.Single(big.Recorder.Commands, c => c.Text.Contains("FROM warehouses", StringComparison.Ordinal));
            var (plan, blocks) = await ExplainAsync(big.App.Database, command);
            var detail = $"{blocks} blocks{Environment.NewLine}{command.Text}{Environment.NewLine}{plan}";
            Assert.False(plan.Contains("Seq Scan on warehouses", StringComparison.Ordinal), detail);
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
        await SeedAsync(app, Tenant, Warehouses);
        await SeedAsync(app, "globex", OtherTenantWarehouses);
        await app.ExecuteAsync(TimeSpan.FromMinutes(5), "VACUUM ANALYZE warehouses");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(app, HttpMethod.Get, manager, "/warehouses")).StatusCode);
        return new BigList(app, manager, recorder);
    }

    private static async Task SeedAsync(InventoryApp app, string tenant, int count) =>
        await app.ExecuteAsync(
            TimeSpan.FromMinutes(5),
            "INSERT INTO warehouses (\"Id\", \"TenantId\", \"Code\", \"NormalizedCode\", \"Name\", \"NormalizedName\", \"Address\", \"StatusId\", \"CreatedAt\", \"UpdatedAt\") " +
            "SELECT gen_random_uuid(), @tenant, 'w-' || lpad(i::text, 6, '0'), 'W-' || lpad(i::text, 6, '0'), 'Name ' || i, 'NAME ' || i, 'Somewhere 1', @status, now(), now() " +
            "FROM generate_series(1, @count) i",
            ("tenant", tenant), ("count", count), ("status", WarehouseStatuses.ActiveValue.Id));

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

    private sealed record BigList(InventoryApp App, Guid Manager, CommandRecorder Recorder) : IAsyncDisposable
    {
        public async Task<string> CursorAtAsync(string query)
        {
            var page = await JsonAsync(await SendAsync(App, HttpMethod.Get, Manager, "/warehouses" + Append(query, "size=100")));
            for (var i = 0; i < 40; i++)
            {
                page = await JsonAsync(await SendAsync(App, HttpMethod.Get, Manager, "/warehouses" + Append(query, $"size=100&after={page.GetProperty("nextCursor").GetString()}")));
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
