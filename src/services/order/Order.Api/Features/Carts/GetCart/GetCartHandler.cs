using BuildingBlocks.Core.Handlers;
using Order.Api.Authorization;
using Order.Api.Persistence;

namespace Order.Api.Features.Carts.GetCart;

public sealed class GetCartHandler(IRequestContext context, OrderDbContext db) : CommandHandler<OrderDbContext>(context, db)
{
    public async Task<CartView> Handle(GetCart query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(OrderPermissions.CartManage, cancellationToken);
        return await CartReader.ReadAsync(Db, User.UserId, cancellationToken);
    }
}
