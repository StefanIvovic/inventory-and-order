using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.ProductCopies.SearchProducts;

public sealed class SearchProductsHandler(IRequestContext context, InventoryDbContext db, ICommandValidation<SearchProducts> validation)
    : CommandHandler<InventoryDbContext>(context, db)
{
    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL prefix match.")]
    public async Task<ProductMatchList> Handle(SearchProducts query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(InventoryPermissions.StockView, cancellationToken);
        await validation.EnsureValidAsync(query, cancellationToken);
        var after = ProductCopyCursor.Decode(query.After);

        var active = Db.ProductCopies.AsNoTracking().Where(p => p.IsActive);
        var matches = Keyset(active, after, query.Size + 1);
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var prefix = Warehouse.Normalize(query.Q);
            var bySku = Keyset(active.Where(p => p.NormalizedSku.StartsWith(prefix)), after, query.Size + 1);
            var byName = Keyset(active.Where(p => p.NormalizedName.StartsWith(prefix)), after, query.Size + 1);
            matches = bySku.Union(byName).OrderBy(p => p.NormalizedSku).Take(query.Size + 1);
        }

        var rows = await matches.ToListAsync(cancellationToken);
        var hasMore = rows.Count > query.Size;
        var page = hasMore ? rows[..query.Size] : rows;
        var next = hasMore ? new ProductCopyCursor(page[^1].NormalizedSku).Encode() : null;

        return new ProductMatchList(page.Select(p => new ProductMatch(p.ProductId, p.Sku, p.Name)).ToList(), next);
    }

    [SuppressMessage("Globalization", "CA1309", Justification = "Translated to a SQL comparison in the column collation.")]
    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL comparison in the column collation.")]
    private static IQueryable<ProductCopy> Keyset(IQueryable<ProductCopy> products, ProductCopyCursor? after, int take)
    {
        if (after is not null)
        {
            var sku = after.Sku;
            products = products.Where(p => string.Compare(p.NormalizedSku, sku) > 0);
        }

        return products.OrderBy(p => p.NormalizedSku).Take(take);
    }
}
