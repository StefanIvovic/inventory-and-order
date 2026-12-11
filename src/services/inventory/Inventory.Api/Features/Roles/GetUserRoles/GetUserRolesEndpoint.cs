using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Roles.GetUserRoles;

public static class GetUserRolesEndpoint
{
    [WolverineGet("/users/{id:guid}/roles")]
    public static Task<UserRoles> Get(Guid id, IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<UserRoles>(new GetUserRoles(id), cancellationToken);
}
