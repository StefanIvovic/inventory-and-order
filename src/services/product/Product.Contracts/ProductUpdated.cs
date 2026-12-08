using Wolverine.Attributes;

namespace Product.Contracts;

[MessageIdentity("product.product-updated.v1")]
public sealed record ProductUpdated(
    Guid ProductId,
    string TenantId,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string Status,
    long Version);