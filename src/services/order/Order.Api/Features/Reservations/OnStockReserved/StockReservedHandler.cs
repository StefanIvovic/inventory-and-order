using BuildingBlocks.Core.Handlers;
using Inventory.Contracts;
using Order.Api.Features.LocalUsers;
using Order.Api.Persistence;

namespace Order.Api.Features.Reservations.OnStockReserved;

public sealed class StockReservedHandler(IEventContext context, OrderDbContext db) : MessageHandler<OrderDbContext>(context, db)
{
    public async Task Handle(StockReserved message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        IdentityEventTenant.EnsureMatches(Tenant, message.TenantId, nameof(StockReserved));
        var order = await OrderLock.LockAsync(Db, message.TenantId, message.OrderId, cancellationToken);
        order?.Confirm(Clock.GetUtcNow());
    }
}
