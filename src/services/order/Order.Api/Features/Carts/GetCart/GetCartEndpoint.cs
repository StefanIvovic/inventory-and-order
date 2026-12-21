using Wolverine;
using Wolverine.Http;

namespace Order.Api.Features.Carts.GetCart;

public static class GetCartEndpoint
{
    [WolverineGet("/cart")]
    public static Task<CartView> Get(IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<CartView>(new GetCart(), cancellationToken);
}
