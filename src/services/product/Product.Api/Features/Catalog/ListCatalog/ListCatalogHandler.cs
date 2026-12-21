using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Catalog;
using Product.Api.Features.Products;
using Product.Api.Persistence;

namespace Product.Api.Features.Catalog.ListCatalog;

public sealed class ListCatalogHandler(IRequestContext context, ProductDbContext db, ICommandValidation<ListCatalog> validation)
    : CommandHandler<ProductDbContext>(context, db)
{
    [SuppressMessage("Globalization", "CA1309", Justification = "Translated to a SQL comparison in the column collation.")]
    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL prefix match.")]
    public async Task<CatalogList> Handle(ListCatalog query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(ProductPermissions.CatalogView, cancellationToken);
        await validation.EnsureValidAsync(query, cancellationToken);
        var after = ProductCursor.Decode(query.After);

        var activeId = ProductStatuses.ActiveValue.Id;
        var products = Db.Products.AsNoTracking().Where(p => p.StatusId == activeId && p.Available > 0);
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
            .Select(p => new { p.Id, p.Sku, p.NormalizedSku, p.Name, p.Price, p.Currency })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > query.Size;
        var page = hasMore ? rows[..query.Size] : rows;
        var items = page.Select(p => new CatalogItem(p.Id, p.Sku, p.Name, TenantCurrency.Trim(p.Price), p.Currency)).ToList();
        var next = hasMore ? new ProductCursor(page[^1].NormalizedSku).Encode() : null;

        return new CatalogList(items, next, total);
    }
}
