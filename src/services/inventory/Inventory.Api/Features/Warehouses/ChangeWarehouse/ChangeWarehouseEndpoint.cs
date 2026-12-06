using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Warehouses.ChangeWarehouse;

public static class ChangeWarehouseEndpoint
{
    [WolverinePut("/warehouses/{id:guid}")]
    public static async Task<IResult> Put(Guid id, ChangeWarehouseBody body, IMessageBus bus, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var changed = await bus.InvokeAsync<WarehouseItem>(new ChangeWarehouse(id, body.Name, body.Address, body.Code), cancellationToken);
        return Results.Ok(changed);
    }
}
