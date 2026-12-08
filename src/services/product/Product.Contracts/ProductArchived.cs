using Wolverine.Attributes;

namespace Product.Contracts;

[MessageIdentity("product.product-archived.v1")]
public sealed record ProductArchived(
    Guid ProductId,
    string TenantId,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string Status,
    long Version);