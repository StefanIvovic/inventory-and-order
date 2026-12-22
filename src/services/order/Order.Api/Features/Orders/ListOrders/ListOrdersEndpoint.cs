using Wolverine;
using Wolverine.Http;

namespace Order.Api.Features.Orders.ListOrders;

public static class ListOrdersEndpoint
{
    [WolverineGet("/orders")]
    public static Task<StaffOrderList> List(
        IMessageBus bus,
        CancellationToken cancellationToken,
        string? q = null,
        string? status = null,
        int size = ListOrders.DefaultSize,
        string? after = null,
        bool includeTotal = false) =>
        bus.InvokeAsync<StaffOrderList>(new ListOrders(q, status, size, after, includeTotal), cancellationToken);
}
