using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Catalog;

public static class CatalogEndpoints
{
    [WolverineGet("/catalog/products")]
    public static Task<CatalogList> List(
        IMessageBus bus,
        CancellationToken cancellationToken,
        string? q = null,
        int size = ListCatalog.DefaultSize,
        string? after = null,
        bool includeTotal = false) =>
        bus.InvokeAsync<CatalogList>(new ListCatalog(q, size, after, includeTotal), cancellationToken);

    [WolverineGet("/catalog/products/{id:guid}")]
    public static Task<CatalogDetail> Get(Guid id, IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<CatalogDetail>(new GetCatalogProduct(id), cancellationToken);
}
