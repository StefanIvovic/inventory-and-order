using BuildingBlocks.Core.Handlers;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Catalog;
using Product.Api.Persistence;

namespace Product.Api.Features.Products.GetProduct;

public sealed class GetProductHandler(IRequestContext context, ProductDbContext db) : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<ProductDetail> Handle(GetProduct query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(ProductPermissions.ProductsView, cancellationToken);
        var product = await Db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == query.Id, cancellationToken)
            ?? throw ProductErrors.NotFound();
        var canManage = await Permissions.HasAsync(ProductPermissions.ProductsManage, cancellationToken);
        return new ProductDetail(
            product.Id, product.Sku, product.Name, product.Description, TenantCurrency.Trim(product.Price), product.Currency, product.Status,
            product.CreatedAt, product.UpdatedAt, ProductActionRules.For(canManage, product.IsActive));
    }
}
