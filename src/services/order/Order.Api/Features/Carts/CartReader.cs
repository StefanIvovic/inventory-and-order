using Microsoft.EntityFrameworkCore;
using Order.Api.Persistence;

namespace Order.Api.Features.Carts;

public static class CartReader
{
    public static async Task<CartView> ReadAsync(OrderDbContext db, Guid customerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var cart = await db.Carts.AsNoTracking()
            .Where(c => c.CustomerId == customerId)
            .Select(c => new { c.Currency })
            .SingleOrDefaultAsync(cancellationToken);

        var rows = await db.CartLines.AsNoTracking()
            .Where(l => l.CustomerId == customerId)
            .Join(db.ProductCopies, l => l.ProductId, p => p.ProductId, (l, p) => new
            {
                l.ProductId,
                l.Quantity,
                l.AddedAt,
                p.Sku,
                p.Name,
                p.Price,
                p.Currency,
                p.IsActive,
                p.Available,
            })
            .OrderBy(r => r.AddedAt)
            .ThenBy(r => r.ProductId)
            .ToListAsync(cancellationToken);

        var lines = rows.Select(r =>
        {
            var price = r.Price ?? 0m;
            var available = r.IsActive
                && r.Sku is not null
                && string.Equals(r.Currency, cart?.Currency, StringComparison.Ordinal)
                && r.Available >= r.Quantity;
            return new CartLineView(r.ProductId, r.Sku ?? string.Empty, r.Name ?? string.Empty, price, r.Quantity, price * r.Quantity, available);
        }).ToList();

        return new CartView(
            lines.Count == 0 ? null : cart?.Currency,
            lines,
            lines.Sum(l => l.Quantity),
            lines.Sum(l => l.LineTotal),
            new CartActions(lines.Count > 0 && lines.TrueForAll(l => l.Available)));
    }
}
