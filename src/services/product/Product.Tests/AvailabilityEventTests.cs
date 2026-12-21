using Inventory.Contracts;
using static Product.Tests.CatalogApi;

namespace Product.Tests;

public sealed class AvailabilityEventTests(ContainersFixture containers)
{
    private const string Tenant = "acme";

    [Fact]
    public async Task AnAvailabilityChangeSetsTheProductsAvailableWithoutChangingItsVersion()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);

        await app.InvokeAsync(Tenant, Changed(product, 7, 1));

        Assert.Equal("7|1|0", await StockAsync(app, product));
    }

    [Fact]
    public async Task AnOlderAvailabilityChangeIsIgnored()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);

        await app.InvokeAsync(Tenant, Changed(product, 5, 3));
        await app.InvokeAsync(Tenant, Changed(product, 9, 2));

        Assert.Equal("5|3|0", await StockAsync(app, product));
    }

    [Fact]
    public async Task ARedeliveredAvailabilityChangeChangesNothing()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);

        await app.InvokeAsync(Tenant, Changed(product, 4, 1));
        await app.InvokeAsync(Tenant, Changed(product, 4, 1));

        Assert.Equal("4|1|0", await StockAsync(app, product));
    }

    [Fact]
    public async Task ParallelAvailabilityChangesEndAtTheNewestVersion()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);

        await Task.WhenAll(Enumerable.Range(1, 20).Reverse().Select(version => app.InvokeAsync(Tenant, Changed(product, version * 10, version))));

        Assert.Equal("200|20|0", await StockAsync(app, product));
    }

    [Fact]
    public async Task AnAvailabilityChangeForAnUnknownProductIsAcknowledged()
    {
        await using var app = await MigratedAsync();

        await app.InvokeAsync(Tenant, Changed(Guid.NewGuid(), 3, 1));

        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM products"));
    }

    [Fact]
    public async Task AnAvailabilityChangeNamingAnotherTenantIsRefused()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);

        await Assert.ThrowsAnyAsync<Exception>(() => app.InvokeAsync(Tenant, Changed(product, 3, 1) with { TenantId = "globex" }));

        Assert.Equal("0|0|0", await StockAsync(app, product));
    }

    [Fact]
    public async Task AnAvailabilityChangeDoesNotReachAnotherTenantsProduct()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);

        await app.InvokeAsync("globex", Changed(product, 3, 1) with { TenantId = "globex" });

        Assert.Equal("0|0|0", await StockAsync(app, product));
    }

    [Fact]
    public async Task AFullyReservedProductLeavesTheCatalog()
    {
        await using var app = await MigratedAsync();
        var product = await ProductAsync(app);
        await app.InvokeAsync(Tenant, Changed(product, 5, 1));
        Assert.Equal(["A"], await CatalogSkusAsync(app));

        await app.InvokeAsync(Tenant, Changed(product, 0, 2, reserved: 5));

        Assert.Equal("0|2|0", await StockAsync(app, product));
        Assert.Empty(await CatalogSkusAsync(app));
    }

    internal static ProductAvailabilityChanged Changed(Guid product, long available, long version, long reserved = 0) =>
        new(Tenant, product, "A", available + reserved, reserved, available, version);

    internal static async Task<Guid> ProductAsync(ProductApp app)
    {
        await CatalogData.AddCurrencyAsync(app, Tenant, "EUR");
        await CatalogData.InsertProductAsync(app, Tenant, "A", "EUR", 1m);
        return await app.ScalarAsync<Guid>("SELECT \"Id\" FROM products WHERE \"TenantId\" = @tenant AND \"Sku\" = 'A'", ("tenant", Tenant));
    }

    internal static async Task<string?> StockAsync(ProductApp app, Guid product) =>
        await app.ScalarAsync<string>("SELECT \"Available\" || '|' || \"StockVersion\" || '|' || \"Version\" FROM products WHERE \"Id\" = @id", ("id", product));

    private static async Task<List<string>> CatalogSkusAsync(ProductApp app)
    {
        var page = await JsonAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), "/catalog/products"));
        return [.. page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("sku").GetString()!)];
    }

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
