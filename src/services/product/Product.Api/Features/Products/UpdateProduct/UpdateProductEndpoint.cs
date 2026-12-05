using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Products.UpdateProduct;

public static class UpdateProductEndpoint
{
    [WolverinePut("/products/{id:guid}")]
    public static async Task<IResult> Update(Guid id, UpdateProductBody body, IMessageBus bus, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        await bus.InvokeAsync(new UpdateProduct(id, body.Name, body.Description, body.Price, body.Currency, body.Sku), cancellationToken);
        return Results.NoContent();
    }
}
