using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Warehouses.ListWarehouses;

public static class ListWarehousesEndpoint
{
    [WolverineGet("/warehouses")]
    public static Task<WarehouseList> List(
        IMessageBus bus,
        CancellationToken cancellationToken,
        string? q = null,
        string status = ListWarehouses.DefaultStatus,
        int size = ListWarehouses.DefaultSize,
        string? after = null,
        bool includeTotal = false) =>
        bus.InvokeAsync<WarehouseList>(new ListWarehouses(q, status, size, after, includeTotal), cancellationToken);
}
