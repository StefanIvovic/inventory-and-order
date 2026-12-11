using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Inventory.Tests;

public sealed class StaffListMigrationTests(ContainersFixture containers)
{
    private const string PreviousMigration = "20261208212708_ProductCopyNameIndex";

    private static readonly Guid Ann = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Bob = Guid.Parse("00000000-0000-0000-0000-000000000002");

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ExistingUsersGetTheirUpperCasedEmailAndAMissingEmailStaysMissing()
    {
        var database = await UpgradedFromPreviousAsync();

        var rows = await QueryAsync(database, "SELECT \"UserId\", \"Email\", \"NormalizedEmail\" FROM local_users ORDER BY \"UserId\"");

        Assert.Equal([$"{Ann}|Ann@Acme.test|ANN@ACME.TEST", $"{Bob}||"], rows);
    }

    [Fact]
    public async Task RollingBackDropsTheColumnAndTheIndexes()
    {
        var database = await UpgradedFromPreviousAsync();
        await using (var context = Context(database))
        {
            await context.GetService<IMigrator>().MigrateAsync(PreviousMigration, Cancellation);
        }

        var columns = await QueryAsync(database, "SELECT column_name FROM information_schema.columns WHERE table_name = 'local_users' AND column_name = 'NormalizedEmail'");
        var indexes = await QueryAsync(database, "SELECT indexname FROM pg_indexes WHERE indexname IN ('ix_local_users_staff_list', 'ix_role_assignments_role_users')");

        Assert.Empty(columns);
        Assert.Empty(indexes);
        Assert.Equal([$"{Ann}|Ann@Acme.test", $"{Bob}|"], await QueryAsync(database, "SELECT \"UserId\", \"Email\" FROM local_users ORDER BY \"UserId\""));
    }

    private async Task<string> UpgradedFromPreviousAsync()
    {
        var database = await containers.Postgres.CreateDatabaseAsync(Cancellation);
        await using (var context = Context(database))
        {
            await context.GetService<IMigrator>().MigrateAsync(PreviousMigration, Cancellation);
        }

        await ExecuteAsync(
            database,
            "INSERT INTO local_users (\"TenantId\", \"UserId\", \"UserType\", \"Email\", \"IsDisabled\") VALUES"
            + $" ('acme', '{Ann}', 'staff', 'Ann@Acme.test', false), ('acme', '{Bob}', 'staff', NULL, false);");

        await using (var context = Context(database))
        {
            await context.Database.MigrateAsync(Cancellation);
        }

        return database;
    }

    private static InventoryDbContext Context(string database) =>
        new(new DbContextOptionsBuilder<InventoryDbContext>().UseNpgsql(database).Options, new TenantContext());

    private static async Task ExecuteAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Cancellation);
    }

    private static async Task<List<string>> QueryAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Cancellation);
        var rows = new List<string>();
        while (await reader.ReadAsync(Cancellation))
        {
            rows.Add(string.Join('|', Enumerable.Range(0, reader.FieldCount).Select(i => reader.IsDBNull(i) ? string.Empty : Convert.ToString(reader.GetValue(i), System.Globalization.CultureInfo.InvariantCulture))));
        }

        return rows;
    }
}
