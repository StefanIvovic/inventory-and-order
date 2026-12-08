using Wolverine.Attributes;

namespace Inventory.Contracts;

[MessageIdentity("inventory.stock-changed.v1")]
public sealed record StockChanged(
    string TenantId,
    Guid ProductId,
    string Sku,
    Guid WarehouseId,
    string WarehouseCode,
    Guid EntryId,
    long WarehouseOnHand,
    long ProductOnHand,
    long Version);
