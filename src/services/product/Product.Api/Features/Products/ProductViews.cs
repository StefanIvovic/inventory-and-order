using System.Text.Json.Serialization;

namespace Product.Api.Features.Products;

public sealed record ProductActions(bool CanEdit, bool CanArchive, bool CanRestore);

public sealed record ProductItem(Guid Id, string Sku, string Name, decimal Price, string Currency, string Status, ProductActions Actions);

public sealed record ProductListActions(bool CanCreate);

public sealed record ProductList(
    IReadOnlyList<ProductItem> Items,
    string? NextCursor,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Total,
    ProductListActions Actions);

public sealed record ProductDetail(
    Guid Id,
    string Sku,
    string Name,
    string? Description,
    decimal Price,
    string Currency,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    ProductActions Actions);

public sealed record CreatedProduct(Guid Id);

public static class ProductActionRules
{
    public static ProductActions For(bool canManage, bool isActive) =>
        new(canManage && isActive, canManage && isActive, canManage && !isActive);
}
