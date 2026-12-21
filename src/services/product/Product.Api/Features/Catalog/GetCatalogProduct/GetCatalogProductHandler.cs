using BuildingBlocks.Core.Handlers;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Catalog;
using Product.Api.Persistence;

namespace Product.Api.Features.Catalog.GetCatalogProduct;

public sealed class GetCatalogProductHandler(IRequestContext context, ProductDbContext db) : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<CatalogDetail> Handle(GetCatalogProduct query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(ProductPermissions.CatalogView, cancellationToken);
        var activeId = ProductStatuses.ActiveValue.Id;
        var product = await Db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == query.Id && p.StatusId == activeId && p.Available > 0, cancellationToken)
            ?? throw ProductErrors.NotFound();
        return new CatalogDetail(product.Id, product.Sku, product.Name, TenantCurrency.Trim(product.Price), product.Currency, product.Description);
    }
}
