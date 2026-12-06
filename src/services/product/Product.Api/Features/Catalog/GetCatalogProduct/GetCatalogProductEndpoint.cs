using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Catalog.GetCatalogProduct;

public static class GetCatalogProductEndpoint
{
    [WolverineGet("/catalog/products/{id:guid}")]
    public static Task<CatalogDetail> Get(Guid id, IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<CatalogDetail>(new GetCatalogProduct(id), cancellationToken);
}
