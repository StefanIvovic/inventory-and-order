using Wolverine.Attributes;

namespace Inventory.Contracts;

[MessageIdentity("inventory.reserve-stock.v1")]
public sealed record ReserveStock(string TenantId, Guid OrderId, IReadOnlyList<ReservationLine> Lines);
