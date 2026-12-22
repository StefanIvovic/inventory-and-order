using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Microsoft.EntityFrameworkCore;
using Order.Api.Authorization;
using Order.Api.Features.Orders;
using Order.Api.Ordering;
using Order.Api.Persistence;

namespace Order.Api.Features.MyOrders.ListMyOrders;

public sealed class ListMyOrdersHandler(IRequestContext context, OrderDbContext db, ICommandValidation<ListMyOrders> validation)
    : CommandHandler<OrderDbContext>(context, db)
{
    public async Task<MyOrderList> Handle(ListMyOrders query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(OrderPermissions.MyOrdersView, cancellationToken);
        await validation.EnsureValidAsync(query, cancellationToken);
        var after = OrderCursor.Decode(query.After);

        var tenantId = Tenant.TenantId;
        var customerId = User.UserId;
        var mine = Db.Orders.AsNoTracking().Where(o => o.TenantId == tenantId && o.CustomerId == customerId);
        var total = query.IncludeTotal ? await mine.CountAsync(cancellationToken) : (int?)null;

        var page = mine;
        if (after is not null)
        {
            var placedAt = after.PlacedAt;
            var id = after.Id;
            page = page.Where(o => EF.Functions.LessThan(ValueTuple.Create(o.PlacedAt, o.Id), ValueTuple.Create(placedAt, id)));
        }

        var rows = await page
            .OrderByDescending(o => o.PlacedAt)
            .ThenByDescending(o => o.Id)
            .Take(query.Size + 1)
            .Select(o => new
            {
                o.Id,
                o.Number,
                o.PlacedAt,
                o.StatusId,
                Units = Db.OrderLines.Where(l => l.TenantId == o.TenantId && l.OrderId == o.Id).Sum(l => l.Quantity),
                o.Total,
                o.Currency,
            })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > query.Size;
        var shown = hasMore ? rows[..query.Size] : rows;
        var items = shown.Select(r => new MyOrderItem(r.Id, r.Number, r.PlacedAt, OrderStatuses.CodeOf(r.StatusId), r.Units, r.Total, r.Currency)).ToList();
        var next = hasMore ? new OrderCursor(shown[^1].PlacedAt, shown[^1].Id).Encode() : null;
        return new MyOrderList(items, next, total);
    }
}
