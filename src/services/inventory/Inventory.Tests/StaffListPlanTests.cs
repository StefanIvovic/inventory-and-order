using System.Net;
using System.Text.Json;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Inventory.Tests.StaffRolesApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class StaffListPlanTests(ContainersFixture containers)
{
    private const int UsersPerTenant = 100_000;
    private const int MaxBlocksPerPage = 1200;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("")]
    [InlineData("?q=u-04")]
    [InlineData("?role=inventory.viewer")]
    [InlineData("?q=u-0&role=inventory.viewer")]
    public async Task DeepPagesAreOneCommandAndCostAboutTheSameAsTheFirst(string filters)
    {
        await using var big = await BigTenantAsync();
        var deep = await big.CursorAtAsync(filters);

        var costs = new List<long>();
        foreach (var query in new[] { filters, Append(filters, $"after={deep}") })
        {
            big.Recorder.Clear();
            var response = await SendAsync(big.App, HttpMethod.Get, big.Manager, "/staff" + query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var command = Assert.Single(big.Recorder.Commands, c => c.Text.Contains("\"NormalizedEmail\"", StringComparison.Ordinal));
            var (plan, blocks) = await ExplainAsync(big.App.Database, command);
            var detail = $"{blocks} blocks{Environment.NewLine}{command.Text}{Environment.NewLine}{plan}";
            Assert.False(plan.Contains("Seq Scan", StringComparison.Ordinal), detail);
            Assert.True(blocks <= MaxBlocksPerPage, detail);
            costs.Add(blocks);
        }

        Assert.True(costs[1] <= (costs[0] * 2) + 50, $"first page {costs[0]} blocks, deep page {costs[1]} blocks");
    }

    private static string Append(string query, string part) => query.Length == 0 ? "?" + part : query + "&" + part;

    private async Task<BigTenant> BigTenantAsync()
    {
        var database = await containers.Postgres.CreateDatabaseAsync(Cancellation);
        var recorder = new CommandRecorder();
        var app = await InventoryApp.StartAsync(
            containers,
            database,
            testServices: services => services.ConfigureDbContext<InventoryDbContext>(options => options.AddInterceptors(recorder)));
        await app.WaitUntilMigratedAsync();
        var manager = await PersonAsync(app, "manager@acme.test", [InventoryRoles.Manager]);
        await SeedAsync(app, Tenant, "acme.test");
        await SeedAsync(app, "globex", "globex.test");
        await app.ExecuteAsync(TimeSpan.FromMinutes(5), "VACUUM ANALYZE local_users, role_assignments");
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(app, HttpMethod.Get, manager, "/staff")).StatusCode);
        return new BigTenant(app, manager, recorder);
    }

    private static async Task SeedAsync(InventoryApp app, string tenant, string domain)
    {
        const string Id = "('00000000-0000-0000-0000-' || lpad(i::text, 12, '0'))::uuid";
        const string Email = "'u-' || lpad(i::text, 6, '0') || '@' || @domain";
        await app.ExecuteAsync(
            TimeSpan.FromMinutes(5),
            "INSERT INTO local_users (\"TenantId\", \"UserId\", \"UserType\", \"Email\", \"NormalizedEmail\", \"IsDisabled\") " +
            $"SELECT @tenant, {Id}, CASE WHEN i % 2 = 0 THEN 'customer' ELSE 'staff' END, {Email}, upper({Email}), i % 20 = 1 " +
            "FROM generate_series(1, @count) i",
            ("tenant", tenant), ("domain", domain), ("count", UsersPerTenant));
        await app.ExecuteAsync(
            TimeSpan.FromMinutes(5),
            "INSERT INTO role_assignments (\"TenantId\", \"UserId\", \"Role\", \"AssignedAt\") " +
            $"SELECT @tenant, {Id}, @role, now() FROM generate_series(1, @count) i WHERE i % 20 = 3",
            ("tenant", tenant), ("role", InventoryRoles.Viewer), ("count", UsersPerTenant));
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

    private sealed record BigTenant(InventoryApp App, Guid Manager, CommandRecorder Recorder) : IAsyncDisposable
    {
        public async Task<string> CursorAtAsync(string query)
        {
            var page = await JsonAsync(await SendAsync(App, HttpMethod.Get, Manager, "/staff" + Append(query, "size=100")));
            for (var i = 0; i < 4; i++)
            {
                page = await JsonAsync(await SendAsync(App, HttpMethod.Get, Manager, "/staff" + Append(query, $"size=100&after={NextCursor(page)}")));
            }

            return NextCursor(page)!;
        }

        public ValueTask DisposeAsync() => App.DisposeAsync();
    }
}
