using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Roles.GetRoles;

public static class RolesEndpoint
{
    [WolverineGet("/roles")]
    public static Task<RolesResponse> Get(IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<RolesResponse>(new GetRoles(), cancellationToken);
}
