using Microsoft.EntityFrameworkCore;
using Order.Api.Persistence;

namespace Order.Api.Features.Carts;

public static class CartLock
{
    public static async Task<Cart> LockAsync(OrderDbContext db, string tenantId, Guid customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO carts ("TenantId", "CustomerId", "UpdatedAt")
            VALUES ({tenantId}, {customerId}, {now})
            ON CONFLICT ("TenantId", "CustomerId") DO NOTHING
            """,
            cancellationToken);

        return await db.Carts
            .FromSql($"""SELECT * FROM carts WHERE "TenantId" = {tenantId} AND "CustomerId" = {customerId} FOR UPDATE""")
            .Include(c => c.Lines)
            .SingleAsync(cancellationToken);
    }
}
