using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Catalog;
using Product.Api.Persistence;

namespace Product.Api.Features.Products.ListProducts;

public sealed class ListProductsHandler(IRequestContext context, ProductDbContext db, ICommandValidation<ListProducts> validation)
    : CommandHandler<ProductDbContext>(context, db)
{
    [SuppressMessage("Globalization", "CA1309", Justification = "Translated to a SQL comparison in the column collation.")]
    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL prefix match.")]
    public async Task<ProductList> Handle(ListProducts query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(ProductPermissions.ProductsView, cancellationToken);
        await validation.EnsureValidAsync(query, cancellationToken);
        var after = ProductCursor.Decode(query.After);
        var canManage = await Permissions.HasAsync(ProductPermissions.ProductsManage, cancellationToken);

        var products = Db.Products.AsNoTracking();
        if (query.Status != ListProducts.AllStatuses)
        {
            var statusId = query.Status == ProductStatuses.Active ? ProductStatuses.ActiveValue.Id : ProductStatuses.ArchivedValue.Id;
            products = products.Where(p => p.StatusId == statusId);
        }

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var prefix = CatalogProduct.Normalize(query.Q);
            products = products.Where(p => p.NormalizedSku.StartsWith(prefix) || p.NormalizedName.StartsWith(prefix));
        }

        var total = query.IncludeTotal ? await products.CountAsync(cancellationToken) : (int?)null;

        if (after is not null)
        {
            var sku = after.Sku;
            products = products.Where(p => string.Compare(p.NormalizedSku, sku) > 0);
        }

        var rows = await products
            .OrderBy(p => p.NormalizedSku)
            .Take(query.Size + 1)
            .Select(p => new { p.Id, p.Sku, p.NormalizedSku, p.Name, p.Price, p.Currency, p.StatusId })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > query.Size;
        var page = hasMore ? rows[..query.Size] : rows;
        var items = page.Select(p =>
        {
            var isActive = p.StatusId == ProductStatuses.ActiveValue.Id;
            return new ProductItem(p.Id, p.Sku, p.Name, TenantCurrency.Trim(p.Price), p.Currency, ProductStatuses.CodeOf(p.StatusId), ProductActionRules.For(canManage, isActive));
        }).ToList();
        var next = hasMore ? new ProductCursor(page[^1].NormalizedSku).Encode() : null;

        return new ProductList(items, next, total, new ProductListActions(canManage));
    }
}
