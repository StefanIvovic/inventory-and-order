using BuildingBlocks.Core.Tenancy;
using Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Product.Api.Persistence;

namespace Product.Tests;

public sealed class TenantCurrencySeedTests(ContainersFixture containers)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ANewTenantGetsEuroAndDollarWithEuroAsTheDefault()
    {
        await using var app = await MigratedAsync();

        await app.InvokeAsync("acme", new TenantCreated("acme", Guid.NewGuid()));

        Assert.Equal("EUR|Euro|2,USD|United States dollar|2", await CurrenciesAsync(app, "acme"));
        Assert.Equal("EUR", await DefaultAsync(app, "acme"));
    }

    [Fact]
    public async Task ARepeatedTenantCreatedKeepsTheTenantsOwnChanges()
    {
        await using var app = await MigratedAsync();
        var admin = Guid.NewGuid();
        await app.InvokeAsync("acme", new TenantCreated("acme", admin));
        await CatalogData.AddCurrencyAsync(app, "acme", "CHF", "Swiss franc");
        await app.ExecuteAsync("UPDATE tenant_settings SET \"DefaultCurrency\" = 'CHF' WHERE \"TenantId\" = 'acme'");
        await app.ExecuteAsync("DELETE FROM tenant_currencies WHERE \"TenantId\" = 'acme' AND \"Code\" = 'USD'");

        await app.InvokeAsync("acme", new TenantCreated("acme", admin));

        Assert.Equal("CHF", await DefaultAsync(app, "acme"));
        Assert.Contains("CHF|Swiss franc|2", await CurrenciesAsync(app, "acme"), StringComparison.Ordinal);
        Assert.DoesNotContain("USD", await CurrenciesAsync(app, "acme"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheMigrationSeedsTenantsProductAlreadyKnows()
    {
        var database = await containers.Postgres.CreateDatabaseAsync(Cancellation);
        await using (var db = Context(database))
        {
            await db.GetService<IMigrator>().MigrateAsync("20261129071544_LocalUsers", Cancellation);
        }

        await using (var connection = new NpgsqlConnection(database))
        {
            await connection.OpenAsync(Cancellation);
            await using var insert = new NpgsqlCommand(
                "INSERT INTO local_users (\"TenantId\", \"UserId\", \"UserType\", \"Email\", \"IsDisabled\") VALUES ('known', gen_random_uuid(), 'staff', NULL, false), ('known', gen_random_uuid(), 'customer', NULL, false)",
                connection);
            await insert.ExecuteNonQueryAsync(Cancellation);
        }

        await using (var db = Context(database))
        {
            await db.Database.MigrateAsync(Cancellation);
        }

        await using var app = await ProductApp.StartAsync(containers, database);
        await app.WaitUntilMigratedAsync();
        Assert.Equal("EUR|Euro|2,USD|United States dollar|2", await CurrenciesAsync(app, "known"));
        Assert.Equal("EUR", await DefaultAsync(app, "known"));
        using var cleanup = new NpgsqlConnection(database);
        NpgsqlConnection.ClearPool(cleanup);
    }

    private static ProductDbContext Context(string database) =>
        new(new DbContextOptionsBuilder<ProductDbContext>().UseNpgsql(database).Options, new TenantContext());

    private static async Task<string?> CurrenciesAsync(ProductApp app, string tenant) =>
        await app.ScalarAsync<string>(
            "SELECT string_agg(\"Code\" || '|' || \"Name\" || '|' || \"MinorUnits\", ',' ORDER BY \"Code\") FROM tenant_currencies WHERE \"TenantId\" = @tenant",
            ("tenant", tenant));

    private static async Task<string?> DefaultAsync(ProductApp app, string tenant) =>
        await app.ScalarAsync<string>("SELECT \"DefaultCurrency\" FROM tenant_settings WHERE \"TenantId\" = @tenant", ("tenant", tenant));

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
