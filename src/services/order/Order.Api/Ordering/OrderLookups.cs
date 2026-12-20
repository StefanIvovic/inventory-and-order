using BuildingBlocks.Lookups;

namespace Order.Api.Ordering;

public static class OrderLookups
{
    public static readonly LookupCatalog Catalog = new(OrderStatuses.Type);
}
