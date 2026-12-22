using Wolverine;
using Wolverine.Http;

namespace Order.Api.Features.Orders.CancelOrder;

public static class CancelOrderEndpoint
{
    [WolverinePost("/orders/{id:guid}/cancel")]
    public static Task<OrderView> Post(Guid id, IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<OrderView>(new CancelOrder(id), cancellationToken);
}
