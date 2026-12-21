using Inventory.Contracts;

namespace Product.Tests;

public sealed class StockEventTests(ContainersFixture containers)
{
    private const string Tenant = "acme";

    [Fact]
    public async Task AStockChangeSetsTheProductsAvailableWithoutChangingItsVersion()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);

        await app.InvokeAsync(Tenant, Changed(product, 7, 1));

        Assert.Equal("7|1|0", await StockAsync(app, product));
    }

    [Fact]
    public async Task AnOlderStockChangeIsIgnored()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);

        await app.InvokeAsync(Tenant, Changed(product, 5, 3));
        await app.InvokeAsync(Tenant, Changed(product, 9, 2));

        Assert.Equal("5|3|0", await StockAsync(app, product));
    }

    [Fact]
    public async Task ARedeliveredStockChangeChangesNothing()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);

        await app.InvokeAsync(Tenant, Changed(product, 4, 1));
        await app.InvokeAsync(Tenant, Changed(product, 4, 1));

        Assert.Equal("4|1|0", await StockAsync(app, product));
    }

    [Fact]
    public async Task ParallelStockChangesEndAtTheNewestVersion()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);

        await Task.WhenAll(Enumerable.Range(1, 20).Reverse().Select(version => app.InvokeAsync(Tenant, Changed(product, version * 10, version))));

        Assert.Equal("200|20|0", await StockAsync(app, product));
    }

    [Fact]
    public async Task AStockChangeForAnUnknownProductIsAcknowledged()
    {
        await using var app = await MigratedAsync();

        await app.InvokeAsync(Tenant, Changed(Guid.NewGuid(), 3, 1));

        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM products"));
    }

    [Fact]
    public async Task AStockChangeNamingAnotherTenantIsRefused()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);

        await Assert.ThrowsAnyAsync<Exception>(() => app.InvokeAsync(Tenant, Changed(product, 3, 1) with { TenantId = "globex" }));

        Assert.Equal("0|0|0", await StockAsync(app, product));
    }

    [Fact]
    public async Task AStockChangeDoesNotReachAnotherTenantsProduct()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);

        await app.InvokeAsync("globex", Changed(product, 3, 1) with { TenantId = "globex" });

        Assert.Equal("0|0|0", await StockAsync(app, product));
    }

    internal static StockChanged Changed(Guid product, long onHand, long version) =>
        new(Tenant, product, "A", Guid.NewGuid(), "MAIN", Guid.NewGuid(), onHand, onHand, version);

    internal static async Task<Guid> ProductAsync(ProductApp app)
    {
        await CatalogData.AddCurrencyAsync(app, Tenant, "EUR");
        await CatalogData.InsertProductAsync(app, Tenant, "A", "EUR", 1m);
        return await app.ScalarAsync<Guid>("SELECT \"Id\" FROM products WHERE \"TenantId\" = @tenant AND \"Sku\" = 'A'", ("tenant", Tenant));
    }

    internal static async Task<string?> StockAsync(ProductApp app, Guid product) =>
        await app.ScalarAsync<string>("SELECT \"Available\" || '|' || \"StockVersion\" || '|' || \"Version\" FROM products WHERE \"Id\" = @id", ("id", product));

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
