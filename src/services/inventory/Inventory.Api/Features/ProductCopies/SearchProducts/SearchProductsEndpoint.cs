using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.ProductCopies.SearchProducts;

public static class SearchProductsEndpoint
{
    [WolverineGet("/products")]
    public static Task<ProductMatchList> Search(
        IMessageBus bus,
        CancellationToken cancellationToken,
        string? q = null,
        int size = SearchProducts.DefaultSize,
        string? after = null) =>
        bus.InvokeAsync<ProductMatchList>(new SearchProducts(q, size, after), cancellationToken);
}
