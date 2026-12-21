using Order.Api.Features.Orders;
using Wolverine;
using Wolverine.Http;

namespace Order.Api.Features.MyOrders.GetMyOrder;

public static class GetMyOrderEndpoint
{
    [WolverineGet("/my/orders/{id:guid}")]
    public static Task<OrderView> Get(Guid id, IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<OrderView>(new GetMyOrder(id), cancellationToken);
}
