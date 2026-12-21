using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.Reservations;

public static class ReservationLocks
{
    public static async Task<Dictionary<Guid, ProductStock>> LockAsync(InventoryDbContext db, string tenantId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(productIds);
        var ids = productIds.Order().ToArray();
        var rows = await db.ProductStock
            .FromSql($"""SELECT * FROM product_stock WHERE "TenantId" = {tenantId} AND "ProductId" = ANY({ids}) ORDER BY "ProductId" FOR UPDATE""")
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(s => s.ProductId);
    }

    public static async Task<Dictionary<Guid, string>> SkusAsync(InventoryDbContext db, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return await db.ProductCopies
            .Where(p => productIds.Contains(p.ProductId))
            .ToDictionaryAsync(p => p.ProductId, p => p.Sku, cancellationToken);
    }
}
