using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Warehouses.DeactivateWarehouse;

public static class DeactivateWarehouseEndpoint
{
    [WolverinePost("/warehouses/{id:guid}/deactivate")]
    public static async Task<IResult> Post(Guid id, IMessageBus bus, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new DeactivateWarehouse(id), cancellationToken);
        return Results.NoContent();
    }
}
