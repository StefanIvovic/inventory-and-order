using Microsoft.EntityFrameworkCore;
using Order.Api.Ordering;
using Order.Api.Persistence;

namespace Order.Api.Features.Carts;

public static class CartChange
{
    public static async Task<CartView> PutAsync(
        OrderDbContext db,
        string tenantId,
        Guid customerId,
        Guid productId,
        Func<Cart, int> quantityOf,
        string quantityField,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(quantityOf);
        var copy = await db.ProductCopies.AsNoTracking().SingleOrDefaultAsync(p => p.ProductId == productId, cancellationToken);
        if (copy is null || !copy.IsKnown || !copy.IsActive)
        {
            throw OrderErrors.ProductNotFound();
        }

        var cart = await CartLock.LockAsync(db, tenantId, customerId, now, cancellationToken);
        var quantity = quantityOf(cart);
        if (quantity > CartLine.MaxQuantity)
        {
            throw CartQuantity.TooMany(quantityField);
        }

        if (quantity > copy.Available && (cart.Currency is null || cart.Currency == copy.Currency))
        {
            throw new NotEnoughStockException(copy.Available);
        }

        cart.Set(productId, quantity, copy.Currency!, now);
        return await CartReader.ViewAsync(db, cart, cancellationToken);
    }
}
