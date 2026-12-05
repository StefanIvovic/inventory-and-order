using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Roles.UnassignRole;

public static class UnassignRoleEndpoint
{
    [WolverineDelete("/users/{id:guid}/roles/{role}")]
    public static async Task<IResult> Delete(Guid id, string role, IMessageBus bus, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new UnassignRole(id, role), cancellationToken);
        return Results.NoContent();
    }
}
