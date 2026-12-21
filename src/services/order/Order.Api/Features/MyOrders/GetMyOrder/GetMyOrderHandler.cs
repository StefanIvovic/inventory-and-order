using BuildingBlocks.Core.Errors;
using BuildingBlocks.Core.Handlers;
using Microsoft.EntityFrameworkCore;
using Order.Api.Authorization;
using Order.Api.Features.Orders;
using Order.Api.Persistence;

namespace Order.Api.Features.MyOrders.GetMyOrder;

public sealed class GetMyOrderHandler(IRequestContext context, OrderDbContext db) : CommandHandler<OrderDbContext>(context, db)
{
    public async Task<OrderView> Handle(GetMyOrder query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(OrderPermissions.MyOrdersView, cancellationToken);

        var order = await Db.Orders.AsNoTracking()
            .Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.Id == query.Id && o.CustomerId == User.UserId, cancellationToken)
            ?? throw new NotFoundException("order");
        return OrderView.ForCustomer(order);
    }
}
