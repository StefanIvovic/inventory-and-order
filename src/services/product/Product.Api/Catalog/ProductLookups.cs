using BuildingBlocks.Lookups;

namespace Product.Api.Catalog;

public static class ProductLookups
{
    public static readonly LookupCatalog Catalog = new(ProductStatuses.Type);
}
