using Wolverine.Attributes;

namespace Inventory.Contracts;

[MessageIdentity("inventory.release-reservation.v1")]
public sealed record ReleaseReservation(string TenantId, Guid OrderId);
