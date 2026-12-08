using Product.Contracts;

namespace Inventory.Tests;

public sealed class ProductCopyEventTests(ContainersFixture containers)
{
    private const string Tenant = "acme";

    public static TheoryData<string, string> EachEvent => new()
    {
        { "created", "SKU-1|SKU-1|Lamp|LAMP|True|3" },
        { "updated", "SKU-1|SKU-1|Lamp|LAMP|True|3" },
        { "archived", "SKU-1|SKU-1|Lamp|LAMP|False|3" },
        { "restored", "SKU-1|SKU-1|Lamp|LAMP|True|3" },
    };

    [Theory]
    [MemberData(nameof(EachEvent))]
    public async Task EachEventCreatesTheCopyWhenThereIsNone(string kind, string expected)
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();

        await app.InvokeAsync(Tenant, Event(kind, product, 3, " SKU-1 ", " Lamp "));

        Assert.Equal(expected, await CopyAsync(app, product));
    }

    [Fact]
    public async Task ANewerEventChangesTheCopy()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await app.InvokeAsync(Tenant, Event("created", product, 1, "SKU-1", "Lamp"));

        await app.InvokeAsync(Tenant, Event("updated", product, 2, "SKU-1", "Desk lamp"));
        Assert.Equal("SKU-1|SKU-1|Desk lamp|DESK LAMP|True|2", await CopyAsync(app, product));

        await app.InvokeAsync(Tenant, Event("archived", product, 3, "SKU-1", "Desk lamp"));
        Assert.Equal("SKU-1|SKU-1|Desk lamp|DESK LAMP|False|3", await CopyAsync(app, product));

        await app.InvokeAsync(Tenant, Event("restored", product, 4, "SKU-1", "Desk lamp"));
        Assert.Equal("SKU-1|SKU-1|Desk lamp|DESK LAMP|True|4", await CopyAsync(app, product));
    }

    [Fact]
    public async Task ARedeliveryChangesNothing()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();

        await app.InvokeAsync(Tenant, Event("created", product, 1, "SKU-1", "Lamp"));
        await app.InvokeAsync(Tenant, Event("created", product, 1, "SKU-1", "Lamp"));

        Assert.Equal("SKU-1|SKU-1|Lamp|LAMP|True|1", await CopyAsync(app, product));
        Assert.Equal(1L, await app.ScalarAsync<long>("SELECT count(*) FROM product_copies"));
    }

    [Fact]
    public async Task AnOlderEventAfterANewerOneIsIgnored()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();

        await app.InvokeAsync(Tenant, Event("restored", product, 4, "SKU-1", "Desk lamp"));
        await app.InvokeAsync(Tenant, Event("archived", product, 3, "SKU-1", "Desk lamp"));
        await app.InvokeAsync(Tenant, Event("created", product, 1, "SKU-1", "Lamp"));

        Assert.Equal("SKU-1|SKU-1|Desk lamp|DESK LAMP|True|4", await CopyAsync(app, product));
    }

    [Fact]
    public async Task ParallelDeliveriesForOneProductEndAtTheNewestVersion()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();

        await Task.WhenAll(Enumerable.Range(1, 8).Select(version =>
            app.InvokeAsync(Tenant, Event(version % 2 == 0 ? "archived" : "restored", product, version, "SKU-1", $"Lamp {version}"))));

        Assert.Equal("SKU-1|SKU-1|Lamp 8|LAMP 8|False|8", await CopyAsync(app, product));
    }

    [Fact]
    public async Task EachTenantKeepsItsOwnCopy()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();

        await app.InvokeAsync(Tenant, Event("created", product, 1, "SKU-1", "Lamp"));
        await app.InvokeAsync("globex", Event("created", product, 2, "SKU-1", "Chair", tenant: "globex"));

        Assert.Equal("SKU-1|SKU-1|Lamp|LAMP|True|1", await CopyAsync(app, product));
        Assert.Equal("SKU-1|SKU-1|Chair|CHAIR|True|2", await CopyAsync(app, product, "globex"));
    }

    [Fact]
    public async Task APayloadForAnotherTenantThanTheEnvelopeIsRefused()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();

        await Assert.ThrowsAnyAsync<Exception>(() => app.InvokeAsync(Tenant, Event("created", product, 1, "SKU-1", "Lamp", tenant: "globex")));

        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM product_copies"));
    }

    internal static object Event(string kind, Guid product, long version, string sku, string name, string tenant = Tenant) => kind switch
    {
        "created" => new ProductCreated(product, tenant, sku, name, null, 10m, "EUR", "active", version),
        "updated" => new ProductUpdated(product, tenant, sku, name, null, 10m, "EUR", "active", version),
        "archived" => new ProductArchived(product, tenant, sku, name, null, 10m, "EUR", "archived", version),
        "restored" => new ProductRestored(product, tenant, sku, name, null, 10m, "EUR", "active", version),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    internal static async Task<string?> CopyAsync(InventoryApp app, Guid product, string tenant = Tenant) =>
        await app.ScalarAsync<string>(
            "SELECT \"Sku\" || '|' || \"NormalizedSku\" || '|' || \"Name\" || '|' || \"NormalizedName\" || '|' || CASE WHEN \"IsActive\" THEN 'True' ELSE 'False' END || '|' || \"Version\" FROM product_copies WHERE \"TenantId\" = @tenant AND \"ProductId\" = @product",
            ("tenant", tenant), ("product", product));

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
