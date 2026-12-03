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
        "stock-entry-kind|adjusted|Adjusted",
        "stock-entry-kind|received|Received",
        "warehouse-status|active|Active",
        "warehouse-status|inactive|Inactive",
    ];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheThreeTypesAreSeededOnStartAtFixedIds()
    {
        await using var app = await MigratedAsync();

        Assert.Equal(SeededRows, await RowsAsync(app.Database));
        Assert.Equal(
            [
                (AdjustmentReasons.TypeCode, Guid.Parse("5c8e2a71-9d3f-4b06-a1e4-7f2b6c9d0e38")),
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
