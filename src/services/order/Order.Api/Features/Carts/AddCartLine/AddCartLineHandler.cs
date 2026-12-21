using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Order.Api.Authorization;
using Order.Api.Persistence;

namespace Order.Api.Features.Carts.AddCartLine;

public sealed class AddCartLineHandler(IRequestContext context, OrderDbContext db, ICommandValidation<AddCartLine> validation)
    : CommandHandler<OrderDbContext>(context, db)
{
    public async Task<CartView> Handle(AddCartLine command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(OrderPermissions.CartManage, cancellationToken);
        await validation.EnsureValidAsync(command, cancellationToken);

        var quantity = (int)command.Quantity;
        return await CartChange.PutAsync(
            Db,
            Tenant.TenantId!,
            User.UserId,
            command.ProductId,
            cart => cart.QuantityOf(command.ProductId) + quantity,
            nameof(command.Quantity),
            Clock.GetUtcNow(),
            cancellationToken);
    }
}
