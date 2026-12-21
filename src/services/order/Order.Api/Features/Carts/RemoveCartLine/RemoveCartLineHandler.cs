using BuildingBlocks.Core.Handlers;
using Order.Api.Authorization;
using Order.Api.Persistence;

namespace Order.Api.Features.Carts.RemoveCartLine;

public sealed class RemoveCartLineHandler(IRequestContext context, OrderDbContext db) : CommandHandler<OrderDbContext>(context, db)
{
    public async Task<CartView> Handle(RemoveCartLine command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(OrderPermissions.CartManage, cancellationToken);

        var now = Clock.GetUtcNow();
        var cart = await CartLock.LockAsync(Db, Tenant.TenantId!, User.UserId, now, cancellationToken);
        cart.Remove(command.ProductId, now);
        return await CartReader.ViewAsync(Db, cart, cancellationToken);
    }
}
