using Inventory.Contracts;
using Product.Contracts;

namespace Order.Tests;

public sealed class ProductCopyEventTests(ContainersFixture containers)
{
    private const string Tenant = "acme";

    public static TheoryData<string, string> EachEvent => new()
    {
        { "created", "SKU-1|Lamp|12.3456|EUR|True|3|0|0" },
        { "updated", "SKU-1|Lamp|12.3456|EUR|True|3|0|0" },
        { "archived", "SKU-1|Lamp|12.3456|EUR|False|3|0|0" },
        { "restored", "SKU-1|Lamp|12.3456|EUR|True|3|0|0" },
    };

    [Theory]
    [MemberData(nameof(EachEvent))]
    public async Task EachProductEventCreatesTheCopyWhenThereIsNone(string kind, string expected)
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();

        await app.InvokeAsync(Tenant, Event(kind, product, 3, "Lamp"));

        Assert.Equal(expected, await CopyAsync(app, product));
    }

    [Fact]
    public async Task ANewerProductEventChangesTheCopyAndAnOlderOneIsIgnored()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await app.InvokeAsync(Tenant, Event("created", product, 1, "Lamp"));

        await app.InvokeAsync(Tenant, Event("updated", product, 3, "Desk lamp", 20m, "USD"));
        await app.InvokeAsync(Tenant, Event("archived", product, 2, "Old lamp"));

        Assert.Equal("SKU-1|Desk lamp|20|USD|True|3|0|0", await CopyAsync(app, product));
    }

    [Fact]
    public async Task ARedeliveryChangesNothing()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();

        await app.InvokeAsync(Tenant, Event("created", product, 1, "Lamp"));
        await app.InvokeAsync(Tenant, Event("created", product, 1, "Lamp"));

        Assert.Equal("SKU-1|Lamp|12.3456|EUR|True|1|0|0", await CopyAsync(app, product));
        Assert.Equal(1L, await app.ScalarAsync<long>("SELECT count(*) FROM product_copies"));
    }

    [Fact]
    public async Task ParallelProductEventsEndAtTheNewestVersion()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();

        await Task.WhenAll(Enumerable.Range(1, 8).Select(version =>
            app.InvokeAsync(Tenant, Event(version % 2 == 0 ? "archived" : "restored", product, version, $"Lamp {version}"))));

        Assert.Equal("SKU-1|Lamp 8|12.3456|EUR|False|8|0|0", await CopyAsync(app, product));
    }

    [Fact]
    public async Task AvailabilityAppliesOnlyANewerStockVersion()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await app.InvokeAsync(Tenant, Event("created", product, 5, "Lamp"));

        await app.InvokeAsync(Tenant, Availability(product, 4, 2));
        await app.InvokeAsync(Tenant, Availability(product, 9, 1));
        await app.InvokeAsync(Tenant, Availability(product, 9, 2));

        Assert.Equal("SKU-1|Lamp|12.3456|EUR|True|5|4|2", await CopyAsync(app, product));
    }

    [Fact]
    public async Task AvailabilityBeforeTheProductKeepsOnlyTheStockUntilTheProductArrives()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();

        await app.InvokeAsync(Tenant, Availability(product, 4, 1));
        Assert.Equal("null|null|null|null|False|0|4|1", await CopyAsync(app, product));

        await app.InvokeAsync(Tenant, Event("created", product, 1, "Lamp"));
        Assert.Equal("SKU-1|Lamp|12.3456|EUR|True|1|4|1", await CopyAsync(app, product));
    }

    [Fact]
    public async Task ParallelAvailabilityAndProductEventsForANewProductKeepBoth()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();

        await Task.WhenAll(
            app.InvokeAsync(Tenant, Availability(product, 4, 1)),
            app.InvokeAsync(Tenant, Event("created", product, 1, "Lamp")));

        Assert.Equal("SKU-1|Lamp|12.3456|EUR|True|1|4|1", await CopyAsync(app, product));
    }

    [Fact]
    public async Task EachTenantKeepsItsOwnCopy()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();

        await app.InvokeAsync(Tenant, Event("created", product, 1, "Lamp"));
        await app.InvokeAsync("globex", Event("created", product, 2, "Chair", tenant: "globex"));
        await app.InvokeAsync("globex", Availability(product, 7, 1, tenant: "globex"));

        Assert.Equal("SKU-1|Lamp|12.3456|EUR|True|1|0|0", await CopyAsync(app, product));
        Assert.Equal("SKU-1|Chair|12.3456|EUR|True|2|7|1", await CopyAsync(app, product, "globex"));
    }

    [Fact]
    public async Task AProductEventForAnotherTenantThanTheEnvelopeIsRefused()
    {
        await using var app = await MigratedAsync();

        await Assert.ThrowsAnyAsync<Exception>(() => app.InvokeAsync(Tenant, Event("created", Guid.NewGuid(), 1, "Lamp", tenant: "globex")));

        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM product_copies"));
    }

    [Fact]
    public async Task AnAvailabilityEventForAnotherTenantThanTheEnvelopeIsRefused()
    {
        await using var app = await MigratedAsync();

        await Assert.ThrowsAnyAsync<Exception>(() => app.InvokeAsync(Tenant, Availability(Guid.NewGuid(), 4, 1, tenant: "globex")));

        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM product_copies"));
    }

    internal static object Event(string kind, Guid product, long version, string name, decimal price = 12.3456m, string currency = "EUR", string tenant = Tenant) => kind switch
    {
        "created" => new ProductCreated(product, tenant, "SKU-1", name, null, price, currency, "active", version),
        "updated" => new ProductUpdated(product, tenant, "SKU-1", name, null, price, currency, "active", version),
        "archived" => new ProductArchived(product, tenant, "SKU-1", name, null, price, currency, "archived", version),
        "restored" => new ProductRestored(product, tenant, "SKU-1", name, null, price, currency, "active", version),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    internal static ProductAvailabilityChanged Availability(Guid product, long available, long version, string tenant = Tenant) =>
        new(tenant, product, "SKU-1", available + 1, 1, available, version);

    internal static async Task<string?> CopyAsync(OrderApp app, Guid product, string tenant = Tenant) =>
        await app.ScalarAsync<string>(
            "SELECT coalesce(\"Sku\", 'null') || '|' || coalesce(\"Name\", 'null') || '|' || coalesce(trim_scale(\"Price\")::text, 'null') || '|' || coalesce(\"Currency\", 'null') || '|' || CASE WHEN \"IsActive\" THEN 'True' ELSE 'False' END || '|' || \"Version\" || '|' || \"Available\" || '|' || \"StockVersion\" FROM product_copies WHERE \"TenantId\" = @tenant AND \"ProductId\" = @product",
            ("tenant", tenant), ("product", product));

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
