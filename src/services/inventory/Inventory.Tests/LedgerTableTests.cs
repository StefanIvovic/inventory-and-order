using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Inventory.Tests;

public sealed class LedgerTableTests(ContainersFixture containers)
{
    private const string Tenant = "acme";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ProductStockOnHandCannotGoBelowZero()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await InsertProductStockAsync(app, product, 0);

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertProductStockAsync(app, Guid.NewGuid(), -1));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.ProductStockOnHandCheck, error.ConstraintName);
    }

    [Fact]
    public async Task OneProductStockRowPerTenantAndProduct()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await InsertProductStockAsync(app, product, 0);
        await InsertProductStockAsync(app, product, 0, "globex");

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertProductStockAsync(app, product, 0));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("PK_product_stock", error.ConstraintName);
    }

    [Fact]
    public async Task StockLevelOnHandCannotGoBelowZero()
    {
        await using var app = await MigratedAsync();
        var warehouse = await InsertWarehouseAsync(app, "W-1");

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertLevelAsync(app, Guid.NewGuid(), warehouse, -1));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.StockLevelOnHandCheck, error.ConstraintName);
    }

    [Fact]
    public async Task AStockLevelNeedsAnExistingWarehouse()
    {
        await using var app = await MigratedAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertLevelAsync(app, Guid.NewGuid(), Guid.NewGuid(), 0));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.StockLevelWarehouseForeignKey, error.ConstraintName);
    }

    [Fact]
    public async Task AWarehouseWithStockLevelsCannotBeDeleted()
    {
        await using var app = await MigratedAsync();
        var warehouse = await InsertWarehouseAsync(app, "W-1");
        await InsertLevelAsync(app, Guid.NewGuid(), warehouse, 0);

        var error = await Assert.ThrowsAsync<PostgresException>(() => app.ExecuteAsync("DELETE FROM warehouses WHERE \"Id\" = @id", ("id", warehouse)));

        Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.StockLevelWarehouseForeignKey, error.ConstraintName);
    }

    [Fact]
    public async Task EntryOnHandAfterCannotGoBelowZero()
    {
        await using var app = await MigratedAsync();
        var (product, warehouse) = await LevelAsync(app);

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertEntryAsync(app, product, warehouse, Guid.NewGuid(), onHandAfter: -1));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.StockEntryOnHandAfterCheck, error.ConstraintName);
    }

    [Fact]
    public async Task AnIdempotencyKeyIsUsedOncePerTenant()
    {
        await using var app = await MigratedAsync();
        var (product, warehouse) = await LevelAsync(app);
        var (theirProduct, theirWarehouse) = await LevelAsync(app, "globex");
        var key = Guid.NewGuid();
        await InsertEntryAsync(app, product, warehouse, key);
        await InsertEntryAsync(app, theirProduct, theirWarehouse, key, tenant: "globex");

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertEntryAsync(app, product, warehouse, key));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.StockEntryKeyIndex, error.ConstraintName);
    }

    [Fact]
    public async Task AnEntryNeedsAnExistingStockLevel()
    {
        await using var app = await MigratedAsync();
        var warehouse = await InsertWarehouseAsync(app, "W-1");

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertEntryAsync(app, Guid.NewGuid(), warehouse, Guid.NewGuid()));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.StockEntryLevelForeignKey, error.ConstraintName);
    }

    [Fact]
    public async Task AStockLevelWithEntriesCannotBeDeleted()
    {
        await using var app = await MigratedAsync();
        var (product, warehouse) = await LevelAsync(app);
        await InsertEntryAsync(app, product, warehouse, Guid.NewGuid());

        var error = await Assert.ThrowsAsync<PostgresException>(() => app.ExecuteAsync("DELETE FROM stock_levels WHERE \"ProductId\" = @id", ("id", product)));

        Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.StockEntryLevelForeignKey, error.ConstraintName);
    }

    [Fact]
    public async Task TheKindMustBeALookupValue()
    {
        await using var app = await MigratedAsync();
        var (product, warehouse) = await LevelAsync(app);

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertEntryAsync(app, product, warehouse, Guid.NewGuid(), kind: Guid.NewGuid()));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.StockEntryKindForeignKey, error.ConstraintName);
    }

    [Fact]
    public async Task TheReasonMustBeALookupValue()
    {
        await using var app = await MigratedAsync();
        var (product, warehouse) = await LevelAsync(app);

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertEntryAsync(app, product, warehouse, Guid.NewGuid(), kind: StockEntryKinds.AdjustedValue.Id, reason: Guid.NewGuid()));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.StockEntryReasonForeignKey, error.ConstraintName);
        await InsertEntryAsync(app, product, warehouse, Guid.NewGuid(), kind: StockEntryKinds.AdjustedValue.Id, reason: AdjustmentReasons.DamagedValue.Id);
    }

    [Fact]
    public async Task TheSequenceIncreasesWithEachEntry()
    {
        await using var app = await MigratedAsync();
        var (product, warehouse) = await LevelAsync(app);
        var keys = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToList();
        foreach (var key in keys)
        {
            await InsertEntryAsync(app, product, warehouse, key);
        }

        var tenant = new TenantContext();
        tenant.Set(Tenant);
        await using var db = new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseNpgsql(app.Database).Options, tenant);
        var ordered = await db.StockEntries.OrderBy(e => e.Sequence).Select(e => e.IdempotencyKey).ToListAsync(Cancellation);

        Assert.Equal(keys, ordered);
    }

    [Fact]
    public async Task EachTenantSeesOnlyItsOwnLedger()
    {
        await using var app = await MigratedAsync();
        var (product, warehouse) = await LevelAsync(app);
        var (theirProduct, theirWarehouse) = await LevelAsync(app, "globex");
        await InsertProductStockAsync(app, product, 5);
        await InsertProductStockAsync(app, theirProduct, 7, "globex");
        await InsertEntryAsync(app, product, warehouse, Guid.NewGuid());
        await InsertEntryAsync(app, theirProduct, theirWarehouse, Guid.NewGuid(), tenant: "globex");

        var tenant = new TenantContext();
        tenant.Set(Tenant);
        await using var db = new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseNpgsql(app.Database).Options, tenant);

        Assert.Equal([product], await db.ProductStock.Select(s => s.ProductId).ToListAsync(Cancellation));
        Assert.Equal([warehouse], await db.StockLevels.Select(l => l.WarehouseId).ToListAsync(Cancellation));
        Assert.Equal([product], await db.StockEntries.Select(e => e.ProductId).ToListAsync(Cancellation));
    }

    private static Task InsertProductStockAsync(InventoryApp app, Guid product, long onHand, string tenant = Tenant) =>
        app.ExecuteAsync(
            "INSERT INTO product_stock (\"TenantId\", \"ProductId\", \"OnHand\", \"Version\") VALUES (@tenant, @product, @onHand, 0)",
            ("tenant", tenant), ("product", product), ("onHand", onHand));

    private static async Task<Guid> InsertWarehouseAsync(InventoryApp app, string code, string tenant = Tenant)
    {
        var id = Guid.NewGuid();
        await app.ExecuteAsync(
            "INSERT INTO warehouses (\"Id\", \"TenantId\", \"Code\", \"NormalizedCode\", \"Name\", \"NormalizedName\", \"Address\", \"StatusId\", \"CreatedAt\", \"UpdatedAt\") VALUES (@id, @tenant, @code, upper(@code), @code, upper(@code), 'Somewhere 1', @status, now(), now())",
            ("id", id), ("tenant", tenant), ("code", code), ("status", WarehouseStatuses.ActiveValue.Id));
        return id;
    }

    private static Task InsertLevelAsync(InventoryApp app, Guid product, Guid warehouse, long onHand, string tenant = Tenant) =>
        app.ExecuteAsync(
            "INSERT INTO stock_levels (\"TenantId\", \"ProductId\", \"WarehouseId\", \"NormalizedSku\", \"NormalizedWarehouseCode\", \"OnHand\", \"UpdatedAt\") VALUES (@tenant, @product, @warehouse, 'SKU-1', 'W-1', @onHand, now())",
            ("tenant", tenant), ("product", product), ("warehouse", warehouse), ("onHand", onHand));

    private static async Task<(Guid Product, Guid Warehouse)> LevelAsync(InventoryApp app, string tenant = Tenant)
    {
        var product = Guid.NewGuid();
        var warehouse = await InsertWarehouseAsync(app, "W-1", tenant);
        await InsertLevelAsync(app, product, warehouse, 0, tenant);
        return (product, warehouse);
    }

    private static Task InsertEntryAsync(InventoryApp app, Guid product, Guid warehouse, Guid key, long onHandAfter = 1, Guid? kind = null, Guid? reason = null, string tenant = Tenant) =>
        app.ExecuteAsync(
            "INSERT INTO stock_entries (\"Id\", \"TenantId\", \"ProductId\", \"WarehouseId\", \"KindId\", \"Quantity\", \"ReasonId\", \"OnHandAfter\", \"UserId\", \"IdempotencyKey\", \"CreatedAt\") VALUES (gen_random_uuid(), @tenant, @product, @warehouse, @kind, 1, @reason, @onHandAfter, gen_random_uuid(), @key, now())",
            ("tenant", tenant), ("product", product), ("warehouse", warehouse), ("kind", kind ?? StockEntryKinds.ReceivedValue.Id),
            ("reason", (object?)reason ?? DBNull.Value), ("onHandAfter", onHandAfter), ("key", key));

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
