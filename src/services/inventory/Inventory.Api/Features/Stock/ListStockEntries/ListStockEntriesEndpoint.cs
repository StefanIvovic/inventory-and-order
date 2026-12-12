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
        string? q = null,
        string? kind = null,
        string? reason = null,
        int size = ListStockEntries.DefaultSize,
        string? after = null,
        bool includeTotal = false) =>
        bus.InvokeAsync<StockEntryList>(new ListStockEntries(productId, warehouseId, q, kind, reason, size, after, includeTotal), cancellationToken);
}
