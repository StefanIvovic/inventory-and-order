using BuildingBlocks.Core.Tenancy;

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
}
