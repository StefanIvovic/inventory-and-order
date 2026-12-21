using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Order.Api.Authorization;
using Order.Api.Persistence;

namespace Order.Api.Features.Carts.SetCartLine;

public sealed class SetCartLineHandler(IRequestContext context, OrderDbContext db, ICommandValidation<SetCartLine> validation)
    : CommandHandler<OrderDbContext>(context, db)
{
    public async Task<CartView> Handle(SetCartLine command, CancellationToken cancellationToken)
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
            _ => quantity,
            nameof(command.Quantity),
            Clock.GetUtcNow(),
            cancellationToken);
    }
}
