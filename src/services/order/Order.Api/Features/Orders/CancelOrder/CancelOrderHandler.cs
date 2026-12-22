using BuildingBlocks.Core.Errors;
using BuildingBlocks.Core.Handlers;
using Inventory.Contracts;
using Order.Api.Authorization;
using Order.Api.Features.Reservations;
using Order.Api.Persistence;
using Wolverine;

namespace Order.Api.Features.Orders.CancelOrder;

public sealed class CancelOrderHandler(IRequestContext context, OrderDbContext db) : CommandHandler<OrderDbContext>(context, db)
{
    public async Task<(OrderView, OutgoingMessages)> Handle(CancelOrder command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(OrderPermissions.OrdersCancel, cancellationToken);
        var tenantId = Tenant.TenantId!;

        var order = await OrderLock.LockAsync(Db, tenantId, command.Id, cancellationToken)
            ?? throw new NotFoundException("order");
        order.Cancel(User.UserId, Clock.GetUtcNow());

        return (OrderView.Of(order, order.CustomerEmail, canCancel: false), [new ReleaseReservation(tenantId, order.Id)]);
    }
}
