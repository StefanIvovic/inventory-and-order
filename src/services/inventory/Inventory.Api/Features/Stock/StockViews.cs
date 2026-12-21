using System.Text.Json.Serialization;

namespace Inventory.Api.Features.Stock;

public sealed record StockItemActions(bool CanAdjust);

public sealed record StockItem(Guid ProductId, string Sku, string ProductName, Guid WarehouseId, string WarehouseCode, long OnHand, long Reserved, long Available, StockItemActions Actions);

public sealed record StockListActions(bool CanReceive);

public sealed record StockList(
    IReadOnlyList<StockItem> Items,
    string? NextCursor,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Total,
    StockListActions Actions);
