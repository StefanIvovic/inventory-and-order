using Inventory.Api.Persistence;
using Inventory.Contracts;

namespace Inventory.Api.Stock;

public static class StockEvents
{
    public static StockChanged Changed(string tenantId, ProductCopy product, Warehouse warehouse, StockEntry entry, ProductStock stock)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentNullException.ThrowIfNull(warehouse);
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(stock);
        return new StockChanged(tenantId, product.ProductId, product.Sku, warehouse.Id, warehouse.Code, entry.Id, entry.OnHandAfter, stock.OnHand, stock.Version);
    }
}
