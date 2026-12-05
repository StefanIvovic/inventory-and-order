using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Products.GetProduct;

public static class GetProductEndpoint
{
    [WolverineGet("/products/{id:guid}")]
    public static Task<ProductDetail> Get(Guid id, IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<ProductDetail>(new GetProduct(id), cancellationToken);
}
