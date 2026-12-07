using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Warehouses.GetWarehouse;

public static class GetWarehouseEndpoint
{
    [WolverineGet("/warehouses/{id:guid}")]
    public static Task<WarehouseItem> Get(Guid id, IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<WarehouseItem>(new GetWarehouse(id), cancellationToken);
}
