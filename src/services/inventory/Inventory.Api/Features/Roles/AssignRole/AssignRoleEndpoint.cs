using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Roles.AssignRole;

public static class AssignRoleEndpoint
{
    [WolverinePut("/users/{id:guid}/roles/{role}")]
    public static async Task<IResult> Put(Guid id, string role, IMessageBus bus, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new AssignRole(id, role), cancellationToken);
        return Results.NoContent();
    }
}
