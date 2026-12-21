using BuildingBlocks.Core.Handlers;
using Inventory.Contracts;
using Microsoft.EntityFrameworkCore;
using Order.Api.Authorization;
using Order.Api.Features.Carts;
using Order.Api.Ordering;
using Order.Api.Persistence;
using Wolverine;

namespace Order.Api.Features.Orders.PlaceOrder;

public sealed class PlaceOrderHandler(IRequestContext context, OrderDbContext db) : CommandHandler<OrderDbContext>(context, db)
{
    public async Task<(OrderPlacement, OutgoingMessages)> Handle(PlaceOrder command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(OrderPermissions.OrdersPlace, cancellationToken);
        var key = IdempotencyKey.Parse(command.IdempotencyKey);
        var tenantId = Tenant.TenantId!;
        var now = Clock.GetUtcNow();

        var cart = await CartLock.LockAsync(Db, tenantId, User.UserId, now, cancellationToken);
        var repeat = await Db.Orders.AsNoTracking().Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.IdempotencyKey == key, cancellationToken);
        if (repeat is not null)
        {
            return repeat.CustomerId == User.UserId
                ? (new OrderPlacement(OrderView.ForCustomer(repeat), Repeated: true), [])
                : throw OrderErrors.IdempotencyKeyReusedError();
        }

        if (cart.Lines.Count == 0)
        {
            throw OrderErrors.CartEmptyError();
        }

        var view = await CartReader.ViewAsync(Db, cart, cancellationToken);
        if (!view.Actions.CanPlaceOrder)
        {
            throw OrderErrors.CartNotOrderableError();
        }

        var email = await Db.LocalUsers.AsNoTracking()
            .Where(u => u.UserId == User.UserId)
            .Select(u => u.Email)
            .SingleOrDefaultAsync(cancellationToken);
        var number = await OrderNumbers.NextAsync(Db, tenantId, cancellationToken);
        var order = CustomerOrder.Place(
            number,
            User.UserId,
            email,
            view.Currency!,
            key,
            [.. view.Lines.Select(l => new OrderLineDraft(l.ProductId, l.Sku, l.Name, l.UnitPrice, l.Quantity))],
            now);
        Db.Orders.Add(order);
        cart.Clear(now);

        var reserve = new ReserveStock(tenantId, order.Id, [.. order.Lines.Select(l => new ReservationLine(l.ProductId, l.Quantity))]);
        return (new OrderPlacement(OrderView.ForCustomer(order), Repeated: false), [reserve]);
    }
}
