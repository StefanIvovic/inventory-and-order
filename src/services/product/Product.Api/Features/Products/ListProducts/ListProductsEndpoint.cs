using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Products.ListProducts;

public static class ListProductsEndpoint
{
    [WolverineGet("/products")]
    public static Task<ProductList> List(
        IMessageBus bus,
        CancellationToken cancellationToken,
        string? q = null,
        string status = ListProducts.DefaultStatus,
        int size = ListProducts.DefaultSize,
        string? after = null,
        bool includeTotal = false) =>
        bus.InvokeAsync<ProductList>(new ListProducts(q, status, size, after, includeTotal), cancellationToken);
}
