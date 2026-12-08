using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Stock.ListStock;

public static class ListStockEndpoint
{
    [WolverineGet("/stock")]
    public static Task<StockList> List(
        IMessageBus bus,
        CancellationToken cancellationToken,
        string? q = null,
        Guid? warehouseId = null,
        int size = ListStock.DefaultSize,
        string? after = null,
        bool includeTotal = false) =>
        bus.InvokeAsync<StockList>(new ListStock(q, warehouseId, size, after, includeTotal), cancellationToken);
}
