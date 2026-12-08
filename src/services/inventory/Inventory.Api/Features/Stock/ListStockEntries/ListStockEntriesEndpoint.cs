using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Stock.ListStockEntries;

public static class ListStockEntriesEndpoint
{
    [WolverineGet("/stock/{productId:guid}/{warehouseId:guid}/entries")]
    public static Task<StockEntryList> List(
        Guid productId,
        Guid warehouseId,
        IMessageBus bus,
        CancellationToken cancellationToken,
        int size = ListStockEntries.DefaultSize,
        string? after = null) =>
        bus.InvokeAsync<StockEntryList>(new ListStockEntries(productId, warehouseId, size, after), cancellationToken);
}
