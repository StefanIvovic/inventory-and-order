using BuildingBlocks.Lookups;

namespace Inventory.Api.Stock;

public static class InventoryLookups
{
    public static readonly LookupCatalog Catalog = new(WarehouseStatuses.Type, StockEntryKinds.Type, AdjustmentReasons.Type, ReservationStatuses.Type);
}
