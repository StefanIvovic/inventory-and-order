using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Stock;

namespace Inventory.Api.Persistence;

public sealed class StockLevel : ITenantOwned
{
    private StockLevel()
    {
    }

    public string TenantId { get; private set; } = string.Empty;

    public Guid ProductId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public string NormalizedSku { get; private set; } = string.Empty;

    public string NormalizedWarehouseCode { get; private set; } = string.Empty;

    public long OnHand { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public long Receive(long quantity, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        OnHand = checked(OnHand + quantity);
        UpdatedAt = now;
        return OnHand;
    }

    public long Adjust(long quantity, DateTimeOffset now)
    {
        if (quantity == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "An adjustment cannot be zero.");
        }

        var after = checked(OnHand + quantity);
        if (after < 0)
        {
            throw StockErrors.StockBelowZeroError();
        }

        OnHand = after;
        UpdatedAt = now;
        return OnHand;
    }
}
