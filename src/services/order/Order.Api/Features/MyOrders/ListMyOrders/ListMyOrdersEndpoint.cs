using Wolverine;
using Wolverine.Http;

namespace Order.Api.Features.MyOrders.ListMyOrders;

public static class ListMyOrdersEndpoint
{
    [WolverineGet("/my/orders")]
    public static Task<MyOrderList> List(
        IMessageBus bus,
        CancellationToken cancellationToken,
        int size = ListMyOrders.DefaultSize,
        string? after = null,
        bool includeTotal = false) =>
        bus.InvokeAsync<MyOrderList>(new ListMyOrders(size, after, includeTotal), cancellationToken);
}
