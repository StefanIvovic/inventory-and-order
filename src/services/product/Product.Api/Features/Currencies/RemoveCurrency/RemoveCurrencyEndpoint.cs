using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Currencies.RemoveCurrency;

public static class RemoveCurrencyEndpoint
{
    [WolverineDelete("/currencies/{code}")]
    public static async Task<IResult> Remove(string code, IMessageBus bus, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new RemoveCurrency(code), cancellationToken);
        return Results.NoContent();
    }
}
