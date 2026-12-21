using Npgsql;
using Order.Api.Persistence;

namespace Order.Tests;

public sealed class ProductCopyTableTests(ContainersFixture containers)
{
    [Fact]
    public async Task OneRowPerTenantAndProduct()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await InsertAsync(app, "acme", product);
        await InsertAsync(app, "globex", product);

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(app, "acme", product));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("PK_product_copies", error.ConstraintName);
    }

    [Fact]
    public async Task ProductFieldsAreEmptyAndStockIsZeroUntilEventsArrive()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await InsertAsync(app, "acme", product);

        Assert.Equal(
            "null|null|null|null|false|0|0|0",
            await app.ScalarAsync<string>(
                "SELECT coalesce(\"Sku\", 'null') || '|' || coalesce(\"Name\", 'null') || '|' || coalesce(\"Price\"::text, 'null') || '|' || coalesce(\"Currency\", 'null') || '|' || \"IsActive\" || '|' || \"Version\" || '|' || \"Available\" || '|' || \"StockVersion\" FROM product_copies WHERE \"ProductId\" = @product",
                ("product", product)));
    }

    [Fact]
    public async Task APriceKeepsProductsFourDecimals()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await app.ExecuteAsync(
            "INSERT INTO product_copies (\"TenantId\", \"ProductId\", \"Sku\", \"Name\", \"Price\", \"Currency\", \"IsActive\", \"Version\") VALUES ('acme', @product, 'A-1', 'Lamp', 12.3456, 'EUR', true, 1)",
            ("product", product));

        Assert.Equal(12.3456m, await app.ScalarAsync<decimal>("SELECT \"Price\" FROM product_copies WHERE \"ProductId\" = @product", ("product", product)));
    }

    [Theory]
    [InlineData("eur")]
    [InlineData("EU")]
    public async Task ACurrencyIsThreeCapitalLetters(string currency)
    {
        await using var app = await MigratedAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => app.ExecuteAsync(
            "INSERT INTO product_copies (\"TenantId\", \"ProductId\", \"Currency\") VALUES ('acme', @product, @currency)",
            ("product", Guid.NewGuid()), ("currency", currency)));

        Assert.Equal(OrderDbContext.ProductCopyCurrencyCheck, error.ConstraintName);
    }

    private static Task InsertAsync(OrderApp app, string tenant, Guid product) =>
        app.ExecuteAsync(
            "INSERT INTO product_copies (\"TenantId\", \"ProductId\") VALUES (@tenant, @product)",
            ("tenant", tenant), ("product", product));

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
