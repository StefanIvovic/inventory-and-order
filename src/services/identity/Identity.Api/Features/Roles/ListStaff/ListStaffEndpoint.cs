using Wolverine;
using Wolverine.Http;

namespace Identity.Api.Features.Roles.ListStaff;

public static class ListStaffEndpoint
{
    [WolverineGet("/staff")]
    public static Task<StaffList> List(
        IMessageBus bus,
        CancellationToken cancellationToken,
        string? q = null,
        string? role = null,
        int size = ListStaff.DefaultSize,
        string? after = null,
        bool includeTotal = false) =>
        bus.InvokeAsync<StaffList>(new ListStaff(q, role, size, after, includeTotal), cancellationToken);
}
