using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Microsoft.EntityFrameworkCore;
using Order.Api.Authorization;
using Order.Api.Ordering;
using Order.Api.Persistence;

namespace Order.Api.Features.Orders.ListOrders;

public sealed class ListOrdersHandler(IRequestContext context, OrderDbContext db, ICommandValidation<ListOrders> validation)
    : CommandHandler<OrderDbContext>(context, db)
{
    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL prefix match.")]
    public async Task<StaffOrderList> Handle(ListOrders query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(OrderPermissions.OrdersView, cancellationToken);
        await validation.EnsureValidAsync(query, cancellationToken);
        var after = OrderCursor.Decode(query.After);
        var mayCancel = await Permissions.HasAsync(OrderPermissions.OrdersCancel, cancellationToken);

        var tenantId = Tenant.TenantId;
        var orders = Db.Orders.AsNoTracking().Where(o => o.TenantId == tenantId);
        if (OrderStatuses.Find(query.Status) is { } status)
        {
            var statusId = status.Id;
            orders = orders.Where(o => o.StatusId == statusId);
        }

        switch (OrderSearch.Parse(query.Q))
        {
            case { MatchesNothing: true }:
                return new StaffOrderList([], null, query.IncludeTotal ? 0 : null);
            case { Number: { } number }:
                orders = orders.Where(o => o.Number == number);
                break;
            case { EmailPrefix: { } prefix }:
                orders = orders.Where(o => o.NormalizedCustomerEmail.StartsWith(prefix));
                break;
        }

        var total = query.IncludeTotal ? await orders.CountAsync(cancellationToken) : (int?)null;
        if (after is not null)
        {
            var placedAt = after.PlacedAt;
            var id = after.Id;
            orders = orders.Where(o => EF.Functions.LessThan(ValueTuple.Create(o.PlacedAt, o.Id), ValueTuple.Create(placedAt, id)));
        }

        var rows = await orders
            .OrderByDescending(o => o.PlacedAt)
            .ThenByDescending(o => o.Id)
            .Take(query.Size + 1)
            .Select(o => new
            {
                o.Id,
                o.Number,
                o.PlacedAt,
                o.CustomerEmail,
                o.StatusId,
                Units = Db.OrderLines.Where(l => l.TenantId == o.TenantId && l.OrderId == o.Id).Sum(l => l.Quantity),
                o.Total,
                o.Currency,
            })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > query.Size;
        var shown = hasMore ? rows[..query.Size] : rows;
        var confirmed = OrderStatuses.ConfirmedValue.Id;
        var items = shown.Select(r => new StaffOrderItem(
            r.Id, r.Number, r.PlacedAt, r.CustomerEmail, OrderStatuses.CodeOf(r.StatusId), r.Units, r.Total, r.Currency,
            new OrderActions(mayCancel && r.StatusId == confirmed))).ToList();
        var next = hasMore ? new OrderCursor(shown[^1].PlacedAt, shown[^1].Id).Encode() : null;
        return new StaffOrderList(items, next, total);
    }
}
