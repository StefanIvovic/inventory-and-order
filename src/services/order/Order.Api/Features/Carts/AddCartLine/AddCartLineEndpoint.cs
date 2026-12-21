using Wolverine;
using Wolverine.Http;

namespace Order.Api.Features.Carts.AddCartLine;

public static class AddCartLineEndpoint
{
    [WolverinePost("/cart/lines")]
    public static Task<CartView> Post(AddCartLineBody body, IMessageBus bus, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return bus.InvokeAsync<CartView>(new AddCartLine(body.ProductId, body.Quantity), cancellationToken);
    }
}
