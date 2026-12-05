using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Products.ArchiveProduct;

public static class ArchiveProductEndpoint
{
    [WolverinePost("/products/{id:guid}/archive")]
    public static async Task<IResult> Archive(Guid id, IMessageBus bus, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new ArchiveProduct(id), cancellationToken);
        return Results.NoContent();
    }
}
