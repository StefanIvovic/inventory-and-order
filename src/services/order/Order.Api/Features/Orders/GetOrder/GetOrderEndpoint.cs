using Wolverine;
using Wolverine.Http;

namespace Order.Api.Features.Orders.GetOrder;

public static class GetOrderEndpoint
{
    [WolverineGet("/orders/{id:guid}")]
    public static Task<OrderView> Get(Guid id, IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<OrderView>(new GetOrder(id), cancellationToken);
}
