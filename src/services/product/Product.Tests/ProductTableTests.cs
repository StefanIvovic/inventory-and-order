using BuildingBlocks.Core.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Product.Api.Persistence;

namespace Product.Tests;

public sealed class ProductTableTests(ContainersFixture containers)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheMigrationCreatesTheEuroAndDollarDefaults()
    {
        await using var app = await MigratedAsync();

        Assert.Equal("Euro|2", await app.ScalarAsync<string>("SELECT \"Name\" || '|' || \"MinorUnits\" FROM default_currencies WHERE \"Code\" = 'EUR'"));
        Assert.Equal("United States dollar|2", await app.ScalarAsync<string>("SELECT \"Name\" || '|' || \"MinorUnits\" FROM default_currencies WHERE \"Code\" = 'USD'"));
        Assert.Equal(2L, await app.ScalarAsync<long>("SELECT count(*) FROM default_currencies"));
    }

    [Fact]
    public async Task OneSkuPerTenantIgnoringCase()
    {
        await using var app = await MigratedAsync();
        await CatalogData.AddCurrencyAsync(app, "acme", "EUR");
        await CatalogData.AddCurrencyAsync(app, "globex", "EUR");
        await CatalogData.InsertProductAsync(app, "acme", "Shirt-1", "EUR", 1m);

        var error = await Assert.ThrowsAsync<PostgresException>(() => CatalogData.InsertProductAsync(app, "acme", "SHIRT-1", "EUR", 1m));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal(ProductDbContext.ProductSkuIndex, error.ConstraintName);
        await CatalogData.InsertProductAsync(app, "globex", "SHIRT-1", "EUR", 1m);
    }

    [Fact]
    public async Task TheDatabaseRefusesANegativePriceAndTooManyDecimalsForACurrencyDefinition()
    {
        await using var app = await MigratedAsync();
        await CatalogData.AddCurrencyAsync(app, "acme", "EUR");

        var price = await Assert.ThrowsAsync<PostgresException>(() => CatalogData.InsertProductAsync(app, "acme", "A", "EUR", -1m));
        var units = await Assert.ThrowsAsync<PostgresException>(() => CatalogData.AddCurrencyAsync(app, "acme", "XYZ", minorUnits: 5));
        var code = await Assert.ThrowsAsync<PostgresException>(() => CatalogData.AddCurrencyAsync(app, "acme", "eu1"));

        Assert.All([price, units, code], e => Assert.Equal(PostgresErrorCodes.CheckViolation, e.SqlState));
    }

    [Fact]
    public async Task AProductWrittenWithoutAVersionStartsAtZero()
    {
        await using var app = await MigratedAsync();
        await CatalogData.AddCurrencyAsync(app, "acme", "EUR");
        await CatalogData.InsertProductAsync(app, "acme", "A", "EUR", 1m);

        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT \"Version\" FROM products WHERE \"Sku\" = 'A'"));
    }

    [Fact]
    public async Task AProductWrittenWithoutStockStartsAtZero()
    {
        await using var app = await MigratedAsync();
        await CatalogData.AddCurrencyAsync(app, "acme", "EUR");
        await CatalogData.InsertProductAsync(app, "acme", "A", "EUR", 1m);

        Assert.Equal("0|0", await app.ScalarAsync<string>("SELECT \"Available\" || '|' || \"StockVersion\" FROM products WHERE \"Sku\" = 'A'"));
    }

    [Fact]
    public async Task TheCatalogIndexHoldsOnlyAvailableProducts()
    {
        await using var app = await MigratedAsync();

        Assert.Equal(
            "CREATE INDEX ix_products_tenant_status_sku_available ON public.products USING btree (\"TenantId\", \"StatusId\", \"NormalizedSku\") WHERE (\"Available\" > 0)",
            await app.ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = @name", ("name", "ix_products_tenant_status_sku_available")));
    }

    [Fact]
    public async Task AProductsCurrencyMustBeInItsTenantsList()
    {
        await using var app = await MigratedAsync();
        await CatalogData.AddCurrencyAsync(app, "globex", "CHF");

        var error = await Assert.ThrowsAsync<PostgresException>(() => CatalogData.InsertProductAsync(app, "acme", "A", "CHF", 1m));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
    }

    [Fact]
    public async Task ACurrencyUsedByAProductOrAsTheDefaultCannotBeDeleted()
    {
        await using var app = await MigratedAsync();
        await CatalogData.AddCurrencyAsync(app, "acme", "EUR");
        await CatalogData.AddCurrencyAsync(app, "acme", "USD");
        await app.ExecuteAsync("INSERT INTO tenant_settings (\"TenantId\", \"DefaultCurrency\") VALUES ('acme', 'EUR')");
        await CatalogData.InsertProductAsync(app, "acme", "A", "USD", 1m);

        foreach (var code in new[] { "EUR", "USD" })
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => app.ExecuteAsync(
                "DELETE FROM tenant_currencies WHERE \"TenantId\" = 'acme' AND \"Code\" = @code", ("code", code)));
            Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
        }
    }

    [Fact]
    public async Task EachTenantSeesOnlyItsOwnCurrenciesAndProducts()
    {
        await using var app = await MigratedAsync();
        await CatalogData.AddCurrencyAsync(app, "acme", "EUR");
        await CatalogData.AddCurrencyAsync(app, "globex", "USD");
        await CatalogData.InsertProductAsync(app, "acme", "A", "EUR", 1m);
        await CatalogData.InsertProductAsync(app, "globex", "B", "USD", 1m);

        var tenant = new TenantContext();
        tenant.Set("acme");
        await using var db = new ProductDbContext(new DbContextOptionsBuilder<ProductDbContext>().UseNpgsql(app.Database).Options, tenant);

        Assert.Equal(["EUR"], await db.TenantCurrencies.Select(c => c.Code).ToListAsync(Cancellation));
        Assert.Equal(["A"], await db.Products.Select(p => p.Sku).ToListAsync(Cancellation));
    }

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
