using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Inventory.Tests;

public sealed class ProductCopyTableTests(ContainersFixture containers)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OneRowPerTenantAndProduct()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await InsertAsync(app, "acme", product, "A-1");
        await InsertAsync(app, "globex", product, "A-1");

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(app, "acme", product, "B-1"));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("PK_product_copies", error.ConstraintName);
    }

    [Fact]
    public async Task OneSkuPerTenantIgnoringCase()
    {
        await using var app = await MigratedAsync();
        await InsertAsync(app, "acme", Guid.NewGuid(), "Shirt-1");

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(app, "acme", Guid.NewGuid(), "SHIRT-1"));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.ProductCopySkuIndex, error.ConstraintName);
        await InsertAsync(app, "globex", Guid.NewGuid(), "SHIRT-1");
    }

    [Fact]
    public async Task ACopyIsSavedAndReadBackWithinItsTenant()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await InsertAsync(app, "globex", Guid.NewGuid(), "G-1");

        await using (var db = Db(app, "acme"))
        {
            db.ProductCopies.Add(ProductCopy.Create(product, 3, " Shirt-1 ", " Red shirt ", isActive: true));
            await db.SaveChangesAsync(Cancellation);
        }

        await using var read = Db(app, "acme");
        var copy = Assert.Single(await read.ProductCopies.ToListAsync(Cancellation));
        Assert.Equal(
            $"acme|{product}|Shirt-1|SHIRT-1|Red shirt|RED SHIRT|True|3",
            $"{copy.TenantId}|{copy.ProductId}|{copy.Sku}|{copy.NormalizedSku}|{copy.Name}|{copy.NormalizedName}|{copy.IsActive}|{copy.Version}");
    }

    private static InventoryDbContext Db(InventoryApp app, string tenant)
    {
        var context = new TenantContext();
        context.Set(tenant);
        return new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseNpgsql(app.Database).Options, context);
    }

    [Fact]
    public async Task NamesAreIndexedWithTheTenantForTheStockSearch()
    {
        await using var app = await MigratedAsync();

        Assert.Equal(
            "CREATE INDEX ix_product_copies_tenant_name ON public.product_copies USING btree (\"TenantId\", \"NormalizedName\")",
            await app.ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = @name", ("name", "ix_product_copies_tenant_name")));
    }

    private static Task InsertAsync(InventoryApp app, string tenant, Guid product, string sku) =>
        app.ExecuteAsync(
            "INSERT INTO product_copies (\"TenantId\", \"ProductId\", \"Sku\", \"NormalizedSku\", \"Name\", \"NormalizedName\", \"IsActive\", \"Version\") VALUES (@tenant, @product, @sku, upper(@sku), @sku, upper(@sku), true, 1)",
            ("tenant", tenant), ("product", product), ("sku", sku));

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
