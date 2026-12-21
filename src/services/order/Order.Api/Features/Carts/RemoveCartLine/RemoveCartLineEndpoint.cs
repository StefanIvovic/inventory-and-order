using Wolverine;
using Wolverine.Http;

namespace Order.Api.Features.Carts.RemoveCartLine;

public static class RemoveCartLineEndpoint
{
    [WolverineDelete("/cart/lines/{productId:guid}")]
    public static Task<CartView> Delete(Guid productId, IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<CartView>(new RemoveCartLine(productId), cancellationToken);
}
