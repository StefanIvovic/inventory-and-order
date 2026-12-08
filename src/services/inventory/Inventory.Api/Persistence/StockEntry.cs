using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Stock;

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

    public static StockEntry Received(Guid productId, Guid warehouseId, long quantity, long onHandAfter, Guid userId, Guid idempotencyKey, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        return new StockEntry
        {
            Id = Guid.CreateVersion7(),
            ProductId = productId,
            WarehouseId = warehouseId,
            KindId = StockEntryKinds.ReceivedValue.Id,
            Quantity = quantity,
            OnHandAfter = onHandAfter,
            UserId = userId,
            IdempotencyKey = idempotencyKey,
            CreatedAt = now,
        };
    }

    public static StockEntry Adjusted(Guid productId, Guid warehouseId, long quantity, Guid reasonId, long onHandAfter, Guid userId, Guid idempotencyKey, DateTimeOffset now)
    {
        if (quantity == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "An adjustment cannot be zero.");
        }

        return new StockEntry
        {
            Id = Guid.CreateVersion7(),
            ProductId = productId,
            WarehouseId = warehouseId,
            KindId = StockEntryKinds.AdjustedValue.Id,
            Quantity = quantity,
            ReasonId = reasonId,
            OnHandAfter = onHandAfter,
            UserId = userId,
            IdempotencyKey = idempotencyKey,
            CreatedAt = now,
        };
    }

    public bool Records(Guid kindId, Guid productId, Guid warehouseId, long quantity, Guid? reasonId) =>
        KindId == kindId && ProductId == productId && WarehouseId == warehouseId && Quantity == quantity && ReasonId == reasonId;
}
