using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Products.RestoreProduct;

public static class RestoreProductEndpoint
{
    [WolverinePost("/products/{id:guid}/restore")]
    public static async Task<IResult> Restore(Guid id, IMessageBus bus, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new RestoreProduct(id), cancellationToken);
        return Results.NoContent();
    }
}
