using BuildingBlocks.Core.Tenancy;

namespace Inventory.Api.Persistence;

public sealed class ReservationLine : ITenantOwned
{
    private ReservationLine()
    {
    }

    internal ReservationLine(Guid orderId, Guid productId, long quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        OrderId = orderId;
        ProductId = productId;
        Quantity = quantity;
    }

    public string TenantId { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    public Guid ProductId { get; private set; }

    public long Quantity { get; private set; }
}
