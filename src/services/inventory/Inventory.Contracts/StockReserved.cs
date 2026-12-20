using Wolverine.Attributes;

namespace Inventory.Contracts;

[MessageIdentity("inventory.stock-reserved.v1")]
public sealed record StockReserved(string TenantId, Guid OrderId);
