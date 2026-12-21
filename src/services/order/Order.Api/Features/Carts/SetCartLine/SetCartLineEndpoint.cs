using Wolverine;
using Wolverine.Http;

namespace Order.Api.Features.Carts.SetCartLine;

public static class SetCartLineEndpoint
{
    [WolverinePut("/cart/lines/{productId:guid}")]
    public static Task<CartView> Put(Guid productId, SetCartLineBody body, IMessageBus bus, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return bus.InvokeAsync<CartView>(new SetCartLine(productId, body.Quantity), cancellationToken);
    }
}
