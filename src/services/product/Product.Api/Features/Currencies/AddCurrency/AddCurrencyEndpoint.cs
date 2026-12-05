using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Currencies.AddCurrency;

public static class AddCurrencyEndpoint
{
    [WolverinePost("/currencies")]
    public static async Task<IResult> Add(AddCurrency command, IMessageBus bus, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await bus.InvokeAsync(command, cancellationToken);
        return Results.Created($"/currencies/{command.Code}", null);
    }
}
