using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Warehouses.CreateWarehouse;

public static class CreateWarehouseEndpoint
{
    [WolverinePost("/warehouses")]
    public static async Task<IResult> Post(CreateWarehouse command, IMessageBus bus, CancellationToken cancellationToken)
    {
        var created = await bus.InvokeAsync<WarehouseItem>(command, cancellationToken);
        return Results.Created($"/warehouses/{created.Id}", created);
    }
}
