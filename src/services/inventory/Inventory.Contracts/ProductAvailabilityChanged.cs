using Wolverine.Attributes;

namespace Inventory.Contracts;

[MessageIdentity("inventory.product-availability-changed.v1")]
public sealed record ProductAvailabilityChanged(
    string TenantId,
    Guid ProductId,
    string Sku,
    long OnHand,
    long Reserved,
    long Available,
    long Version);
