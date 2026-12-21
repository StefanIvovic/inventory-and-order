using Microsoft.EntityFrameworkCore;
using Order.Api.Persistence;

namespace Order.Api.Features.Reservations;

public static class OrderLock
{
    public static Task<CustomerOrder?> LockAsync(OrderDbContext db, string tenantId, Guid orderId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Orders
            .FromSql($"""SELECT * FROM orders WHERE "TenantId" = {tenantId} AND "Id" = {orderId} FOR UPDATE""")
            .Include(o => o.Lines)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
