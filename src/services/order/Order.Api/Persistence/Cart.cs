using BuildingBlocks.Core.Tenancy;
using Order.Api.Carts;

namespace Order.Api.Persistence;

public sealed class Cart : ITenantOwned
{
    private readonly List<CartLine> lines = [];

    private Cart()
    {
    }

    public string TenantId { get; private set; } = string.Empty;

    public Guid CustomerId { get; private set; }

    public string? Currency { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<CartLine> Lines => lines;

    public static Cart Empty(Guid customerId, DateTimeOffset now) => new() { CustomerId = customerId, UpdatedAt = now };

    public int QuantityOf(Guid productId) => Find(productId)?.Quantity ?? 0;

    public void Add(Guid productId, int quantity, string currency, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        Set(productId, QuantityOf(productId) + quantity, currency, now);
    }

    public void Set(Guid productId, int quantity, string currency, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quantity, CartLine.MaxQuantity);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        if (Currency is not null && !string.Equals(Currency, currency, StringComparison.Ordinal))
        {
            throw new CartCurrencyException(Currency);
        }

        var line = Find(productId);
        if (line is null)
        {
            lines.Add(new CartLine(CustomerId, productId, quantity, now));
        }
        else
        {
            line.SetQuantity(quantity);
        }

        Currency = currency;
        UpdatedAt = now;
    }

    public bool Remove(Guid productId, DateTimeOffset now)
    {
        var line = Find(productId);
        if (line is null)
        {
            return false;
        }

        lines.Remove(line);
        if (lines.Count == 0)
        {
            Currency = null;
        }

        UpdatedAt = now;
        return true;
    }

    public void Clear(DateTimeOffset now)
    {
        lines.Clear();
        Currency = null;
        UpdatedAt = now;
    }

    private CartLine? Find(Guid productId) => lines.Find(line => line.ProductId == productId);
}
