using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Currencies;

public static class CurrencyEndpoints
{
    [WolverineGet("/currencies")]
    public static Task<CurrencyList> List(IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<CurrencyList>(new ListCurrencies(), cancellationToken);

    [WolverinePost("/currencies")]
    public static async Task<IResult> Add(AddCurrency command, IMessageBus bus, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await bus.InvokeAsync(command, cancellationToken);
        return Results.Created($"/currencies/{command.Code}", null);
    }

    [WolverineDelete("/currencies/{code}")]
    public static async Task<IResult> Remove(string code, IMessageBus bus, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new RemoveCurrency(code), cancellationToken);
        return Results.NoContent();
    }
}
