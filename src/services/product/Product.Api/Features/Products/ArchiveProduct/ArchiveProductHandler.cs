using BuildingBlocks.Core.Handlers;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Catalog;
using Product.Api.Persistence;
using Wolverine;

namespace Product.Api.Features.Products.ArchiveProduct;

public sealed class ArchiveProductHandler(IRequestContext context, ProductDbContext db) : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(ArchiveProduct command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(ProductPermissions.ProductsManage, cancellationToken);
        var product = await Db.Products.SingleOrDefaultAsync(p => p.Id == command.Id, cancellationToken) ?? throw ProductErrors.NotFound();
        return product.Archive(Clock.GetUtcNow()) ? [.. ProductEvents.Archived(product, Tenant.TenantId!)] : [];
    }
}
