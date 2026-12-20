using Wolverine.Attributes;

namespace Inventory.Contracts;

[MessageIdentity("inventory.stock-reservation-rejected.v1")]
public sealed record StockReservationRejected(string TenantId, Guid OrderId, IReadOnlyList<ReservationShortage> Shortages);
