using Wolverine.Attributes;

namespace Product.Contracts;

[MessageIdentity("product.product-created.v1")]
public sealed record ProductCreated(
    Guid ProductId,
    string TenantId,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string Status,
    long Version);