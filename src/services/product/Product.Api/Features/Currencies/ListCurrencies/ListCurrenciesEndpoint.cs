using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Currencies.ListCurrencies;

public static class ListCurrenciesEndpoint
{
    [WolverineGet("/currencies")]
    public static Task<CurrencyList> List(IMessageBus bus, CancellationToken cancellationToken) =>
        bus.InvokeAsync<CurrencyList>(new ListCurrencies(), cancellationToken);
}
