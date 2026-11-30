using BuildingBlocks.Core.Errors;

namespace Product.Api.Catalog;

public static class ProductErrors
{
    public const string SkuTaken = "product-sku-taken";

    public static NotFoundException NotFound() => new("product");

    public static DomainException SkuTakenError() =>
        new(SkuTaken, DomainErrorKind.Conflict, "Another product in this tenant already uses this SKU.");

    public static DomainException Archived() =>
        new("product-archived", DomainErrorKind.Conflict, "The product is archived. Restore it before editing.");

    public static DomainException SkuImmutable() =>
        new("sku-immutable", DomainErrorKind.Rule, "A product's SKU cannot be changed.");
}
