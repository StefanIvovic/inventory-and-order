using BuildingBlocks.Core.Errors;
using BuildingBlocks.Core.Handlers;
using Microsoft.EntityFrameworkCore;
using Order.Api.Authorization;
using Order.Api.Persistence;

namespace Order.Api.Features.Orders.GetOrder;

public sealed class GetOrderHandler(IRequestContext context, OrderDbContext db) : CommandHandler<OrderDbContext>(context, db)
{
    public async Task<OrderView> Handle(GetOrder query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(OrderPermissions.OrdersView, cancellationToken);

        var order = await Db.Orders.AsNoTracking()
            .Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.Id == query.Id, cancellationToken)
            ?? throw new NotFoundException("order");
        return await StaffOrderViews.ForStaffAsync(order, Permissions, cancellationToken);
    }
}
