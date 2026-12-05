using BuildingBlocks.Core.Handlers;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Catalog;
using Product.Api.Persistence;
using Wolverine;

namespace Product.Api.Features.Products.RestoreProduct;

public sealed class RestoreProductHandler(IRequestContext context, ProductDbContext db) : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(RestoreProduct command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(ProductPermissions.ProductsManage, cancellationToken);
        var product = await Db.Products.SingleOrDefaultAsync(p => p.Id == command.Id, cancellationToken) ?? throw ProductErrors.NotFound();
        return product.Restore(Clock.GetUtcNow()) ? [.. ProductEvents.Restored(product, Tenant.TenantId!)] : [];
    }
}
