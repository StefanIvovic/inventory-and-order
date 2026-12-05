using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Products.CreateProduct;

public static class CreateProductEndpoint
{
    [WolverinePost("/products")]
    public static async Task<IResult> Post(CreateProduct command, IMessageBus bus, CancellationToken cancellationToken)
    {
        var created = await bus.InvokeAsync<CreatedProduct>(command, cancellationToken);
        return Results.Created($"/products/{created.Id}", created);
    }
}
