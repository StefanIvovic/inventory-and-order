using BuildingBlocks.Core.Handlers;
using Inventory.Contracts;
using Order.Api.Features.LocalUsers;
using Order.Api.Persistence;

namespace Order.Api.Features.Reservations.OnStockReservationRejected;

public sealed class StockReservationRejectedHandler(IEventContext context, OrderDbContext db) : MessageHandler<OrderDbContext>(context, db)
{
    public async Task Handle(StockReservationRejected message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        IdentityEventTenant.EnsureMatches(Tenant, message.TenantId, nameof(StockReservationRejected));
        var order = await OrderLock.LockAsync(Db, message.TenantId, message.OrderId, cancellationToken);
        order?.Reject(
            [.. message.Shortages.Select(s => (s.ProductId, s.Requested - s.Available))],
            Clock.GetUtcNow());
    }
}
