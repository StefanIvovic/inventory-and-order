using Microsoft.EntityFrameworkCore;
using Order.Api.Persistence;

namespace Order.Api.Features.Carts;

public static class CartReader
{
    private static readonly CartView EmptyCart = new(null, [], 0, 0m, new CartActions(false));

    public static async Task<CartView> ReadAsync(OrderDbContext db, Guid customerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var cart = await db.Carts.AsNoTracking()
            .Include(c => c.Lines)
            .SingleOrDefaultAsync(c => c.CustomerId == customerId, cancellationToken);
        return cart is null ? EmptyCart : await ViewAsync(db, cart, cancellationToken);
    }

    public static async Task<CartView> ViewAsync(OrderDbContext db, Cart cart, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(cart);
        var ids = cart.Lines.Select(l => l.ProductId).ToList();
        var copies = await db.ProductCopies.AsNoTracking()
            .Where(p => ids.Contains(p.ProductId))
            .ToDictionaryAsync(p => p.ProductId, cancellationToken);

        var lines = cart.Lines
            .Where(l => copies.ContainsKey(l.ProductId))
            .OrderBy(l => l.AddedAt)
            .ThenBy(l => l.ProductId)
            .Select(l => Line(l, copies[l.ProductId], cart.Currency))
            .ToList();
        if (lines.Count == 0)
        {
            return EmptyCart;
        }

        return new CartView(
            cart.Currency,
            lines,
            lines.Sum(l => l.Quantity),
            lines.Sum(l => l.LineTotal),
            new CartActions(lines.TrueForAll(l => l.Available)));
    }

    private static CartLineView Line(CartLine line, ProductCopy copy, string? currency)
    {
        var price = copy.Price ?? 0m;
        var available = copy.IsKnown
            && copy.IsActive
            && string.Equals(copy.Currency, currency, StringComparison.Ordinal)
            && copy.Available >= line.Quantity;
        return new CartLineView(line.ProductId, copy.Sku ?? string.Empty, copy.Name ?? string.Empty, price, line.Quantity, price * line.Quantity, available);
    }
}
