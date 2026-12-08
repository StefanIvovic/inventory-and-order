using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.Stock;

public static class StockLock
{
    public static async Task<Warehouse?> ShareWarehouseAsync(InventoryDbContext db, Guid warehouseId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return await db.Warehouses
            .FromSql($"""SELECT * FROM warehouses WHERE "Id" = {warehouseId} FOR SHARE""")
            .SingleOrDefaultAsync(cancellationToken);
    }

    public static async Task<ProductStock> LockProductAsync(InventoryDbContext db, string tenantId, Guid productId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO product_stock ("TenantId", "ProductId", "OnHand", "Version")
            VALUES ({tenantId}, {productId}, 0, 0)
            ON CONFLICT ("TenantId", "ProductId") DO NOTHING
            """,
            cancellationToken);
        return await db.ProductStock
            .FromSql($"""SELECT * FROM product_stock WHERE "TenantId" = {tenantId} AND "ProductId" = {productId} FOR UPDATE""")
            .SingleAsync(cancellationToken);
    }

    public static async Task<StockLevel> LevelAsync(
        InventoryDbContext db, string tenantId, ProductCopy product, Warehouse warehouse, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(product);
        ArgumentNullException.ThrowIfNull(warehouse);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO stock_levels ("TenantId", "ProductId", "WarehouseId", "NormalizedSku", "NormalizedWarehouseCode", "OnHand", "UpdatedAt")
            VALUES ({tenantId}, {product.ProductId}, {warehouse.Id}, {product.NormalizedSku}, {warehouse.NormalizedCode}, 0, {now})
            ON CONFLICT ("TenantId", "ProductId", "WarehouseId") DO NOTHING
            """,
            cancellationToken);
        return await db.StockLevels.SingleAsync(l => l.ProductId == product.ProductId && l.WarehouseId == warehouse.Id, cancellationToken);
    }
}
