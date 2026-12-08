using BuildingBlocks.Core.Tenancy;

namespace Inventory.Api.Persistence;

public sealed class StockEntry : ITenantOwned
{
    private StockEntry()
    {
    }

    public Guid Id { get; private set; }

    public long Sequence { get; private set; }

    public string TenantId { get; private set; } = string.Empty;

    public Guid ProductId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public Guid KindId { get; private set; }

    public long Quantity { get; private set; }

    public Guid? ReasonId { get; private set; }

    public long OnHandAfter { get; private set; }

    public Guid UserId { get; private set; }

    public Guid IdempotencyKey { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
