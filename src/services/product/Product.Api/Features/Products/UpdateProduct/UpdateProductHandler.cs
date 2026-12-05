using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Catalog;
using Product.Api.Persistence;
using Wolverine;

namespace Product.Api.Features.Products.UpdateProduct;

public sealed class UpdateProductHandler(IRequestContext context, ProductDbContext db, ICommandValidation<UpdateProduct> validation)
    : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(UpdateProduct command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(ProductPermissions.ProductsManage, cancellationToken);
        await validation.EnsureValidAsync(command, cancellationToken);

        var product = await Db.Products.SingleOrDefaultAsync(p => p.Id == command.Id, cancellationToken) ?? throw ProductErrors.NotFound();
        if (command.Sku is not null && command.Sku != product.Sku)
        {
            throw ProductErrors.SkuImmutable();
        }

        var changed = product.Edit(command.Name, command.Description, command.Currency, command.Price, Clock.GetUtcNow());
        return changed ? [.. ProductEvents.Updated(product, Tenant.TenantId!)] : [];
    }
}
