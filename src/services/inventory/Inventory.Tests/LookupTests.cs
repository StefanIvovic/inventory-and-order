using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Lookups;
using BuildingBlocks.Testing;
using Inventory.Api.Stock;
using Npgsql;

namespace Inventory.Tests;

public sealed class LookupTests(ContainersFixture containers)
{
    private static readonly string[] SeededRows =
    [
        "adjustment-reason|count-correction|Count correction",
        "adjustment-reason|damaged|Damaged",
        "adjustment-reason|lost|Lost",
        "adjustment-reason|other|Other",
        "reservation-status|held|Held",
        "reservation-status|released|Released",
        "stock-entry-kind|adjusted|Adjusted",
        "stock-entry-kind|received|Received",
        "warehouse-status|active|Active",
        "warehouse-status|inactive|Inactive",
    ];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheFourTypesAreSeededOnStartAtFixedIds()
    {
        await using var app = await MigratedAsync();

        Assert.Equal(SeededRows, await RowsAsync(app.Database));
        Assert.Equal(
            [
                (AdjustmentReasons.TypeCode, Guid.Parse("5c8e2a71-9d3f-4b06-a1e4-7f2b6c9d0e38")),
                (ReservationStatuses.TypeCode, Guid.Parse("46ce81a8-356a-4a00-af54-fd2c66ed1654")),
                (StockEntryKinds.TypeCode, Guid.Parse("e1b47d2c-6a85-4f93-8c0e-3d9a5f1b7e62")),
                (WarehouseStatuses.TypeCode, Guid.Parse("9f3a6c1e-2b7d-4e58-b4a0-6c1e8d2f3a97")),
            ],
            await TypeIdsAsync(app.Database));
        Assert.Equal(
            InventoryLookups.Catalog.Types.SelectMany(t => t.Values).Select(v => v.Id).Order(),
            (await ValueIdsAsync(app.Database)).Order());
    }

    [Fact]
    public async Task StartingAgainOnTheSameDatabaseChangesNothing()
    {
        string database;
        await using (var first = await MigratedAsync())
        {
            database = first.Database;
        }

        await using var second = await InventoryApp.StartAsync(containers, database);
        await second.WaitUntilMigratedAsync();

        Assert.Equal(SeededRows, await RowsAsync(database));
        Assert.Equal(
            InventoryLookups.Catalog.Types.SelectMany(t => t.Values).Select(v => v.Id).Order(),
            (await ValueIdsAsync(database)).Order());
    }

    [Fact]
    public async Task StartIsRefusedWhenAValueCannotBeSeeded()
    {
        string database;
        await using (var first = await MigratedAsync())
        {
            database = first.Database;
            await first.ExecuteAsync("DELETE FROM lookup_values WHERE \"Id\" = @id", ("id", AdjustmentReasons.DamagedValue.Id));
            await first.ExecuteAsync(
                "INSERT INTO lookup_values (\"Id\", \"Code\", \"Name\", \"LookupTypeId\") VALUES (@id, 'damaged', 'Damaged', @type)",
                ("id", Guid.NewGuid()), ("type", AdjustmentReasons.Type.Id));
        }

        var failure = await Assert.ThrowsAnyAsync<Exception>(async () => await InventoryApp.StartAsync(containers, database));

        Assert.Contains(Chain(failure), e => e is LookupSeedException);
    }

    public static TheoryData<string> Callers => ["staff", "customer", "platform"];

    [Theory]
    [InlineData(WarehouseStatuses.TypeCode, "active|Active,inactive|Inactive")]
    [InlineData(StockEntryKinds.TypeCode, "adjusted|Adjusted,received|Received")]
    [InlineData(AdjustmentReasons.TypeCode, "count-correction|Count correction,damaged|Damaged,lost|Lost,other|Other")]
    public async Task EachTypeListsItsValues(string typeCode, string expected)
    {
        await using var app = await MigratedAsync();

        var response = await GetAsync(app, typeCode, InventoryApp.StaffToken(Guid.NewGuid(), "acme"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expected.Split(','), await ItemsAsync(response));
    }

    [Theory]
    [MemberData(nameof(Callers))]
    public async Task EverySignedInUserReadsTheValues(string caller)
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        var token = caller switch
        {
            "staff" => InventoryApp.StaffToken(user, "acme"),
            "customer" => InventoryApp.CustomerToken(user, "acme"),
            _ => TestTokens.Platform(user, InventoryApp.Audience),
        };

        var response = await GetAsync(app, WarehouseStatuses.TypeCode, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["active|Active", "inactive|Inactive"], await ItemsAsync(response));
    }

    [Fact]
    public async Task AnonymousCallerIs401()
    {
        await using var app = await MigratedAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(app, WarehouseStatuses.TypeCode, null)).StatusCode);
    }

    private static async Task<HttpResponseMessage> GetAsync(InventoryApp app, string typeCode, string? token)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/lookups/{typeCode}/values");
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request, Cancellation);
    }

    private static async Task<List<string>> ItemsAsync(HttpResponseMessage response)
    {
        var page = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return [.. page.GetProperty("items").EnumerateArray().Select(i => $"{i.GetProperty("code").GetString()}|{i.GetProperty("name").GetString()}")];
    }

    private static IEnumerable<Exception> Chain(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            yield return current;
            if (current is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions.SelectMany(Chain))
                {
                    yield return inner;
                }
            }
        }
    }

    private static Task<List<string>> RowsAsync(string database) => QueryAsync(
        database,
        "SELECT row FROM (SELECT t.\"Code\" || '|' || v.\"Code\" || '|' || v.\"Name\" AS row FROM lookup_values v JOIN lookup_types t ON t.\"Id\" = v.\"LookupTypeId\") r ORDER BY row COLLATE \"C\"",
        reader => reader.GetString(0));

    private static Task<List<(string, Guid)>> TypeIdsAsync(string database) => QueryAsync(
        database,
        "SELECT \"Code\", \"Id\" FROM lookup_types ORDER BY \"Code\" COLLATE \"C\"",
        reader => (reader.GetString(0), reader.GetGuid(1)));

    private static Task<List<Guid>> ValueIdsAsync(string database) => QueryAsync(
        database,
        "SELECT \"Id\" FROM lookup_values",
        reader => reader.GetGuid(0));

    private static async Task<List<T>> QueryAsync<T>(string database, string sql, Func<NpgsqlDataReader, T> read)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Cancellation);
        var rows = new List<T>();
        while (await reader.ReadAsync(Cancellation))
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
