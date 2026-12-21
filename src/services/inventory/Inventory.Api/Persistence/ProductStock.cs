using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Stock;

namespace Inventory.Api.Persistence;

public sealed class ProductStock : ITenantOwned
{
    private ProductStock()
    {
    }

    public string TenantId { get; private set; } = string.Empty;

    public Guid ProductId { get; private set; }

    public long OnHand { get; private set; }

    public long Reserved { get; private set; }

    public long Available => OnHand - Reserved;

    public long Version { get; private set; }

    public void Apply(long quantity)
    {
        if (checked(OnHand + quantity) < Reserved)
        {
            throw new StockReservedException(Reserved);
        }

        OnHand = checked(OnHand + quantity);
        Version++;
    }

    public void Reserve(long quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quantity, Available);
        Reserved += quantity;
        Version++;
    }

    public void Release(long quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quantity, Reserved);
        Reserved -= quantity;
        Version++;
    }
}
