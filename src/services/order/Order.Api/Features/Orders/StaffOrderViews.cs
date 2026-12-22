using BuildingBlocks.Core.Permissions;
using Order.Api.Authorization;
using Order.Api.Persistence;

namespace Order.Api.Features.Orders;

public static class StaffOrderViews
{
    public static async Task<OrderView> ForStaffAsync(CustomerOrder order, IPermissionManager permissions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(permissions);
        var mayCancel = await permissions.HasAsync(OrderPermissions.OrdersCancel, cancellationToken);
        return OrderView.Of(order, order.CustomerEmail, mayCancel && order.CanCancel);
    }
}
