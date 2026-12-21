using Microsoft.EntityFrameworkCore;
using Order.Api.Persistence;

namespace Order.Api.Features.ProductCopies;

public static class ProductCopyRows
{
    public static async Task<ProductCopy> LockAsync(OrderDbContext db, string tenantId, Guid productId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO product_copies ("TenantId", "ProductId")
            VALUES ({tenantId}, {productId})
            ON CONFLICT ("TenantId", "ProductId") DO NOTHING
            """,
            cancellationToken);

        return await db.ProductCopies
            .FromSql($"""SELECT * FROM product_copies WHERE "TenantId" = {tenantId} AND "ProductId" = {productId} FOR UPDATE""")
            .SingleAsync(cancellationToken);
    }
}
