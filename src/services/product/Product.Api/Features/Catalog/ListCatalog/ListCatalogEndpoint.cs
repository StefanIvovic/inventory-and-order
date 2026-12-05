using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Catalog.ListCatalog;

public static class ListCatalogEndpoint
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
}
