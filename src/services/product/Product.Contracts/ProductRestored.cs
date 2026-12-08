using Wolverine.Attributes;

namespace Product.Contracts;

[MessageIdentity("product.product-restored.v1")]
public sealed record ProductRestored(
    Guid ProductId,
    string TenantId,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string Status,
    long Version);