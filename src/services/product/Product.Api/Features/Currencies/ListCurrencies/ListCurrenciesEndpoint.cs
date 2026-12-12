using Wolverine;
using Wolverine.Http;

namespace Product.Api.Features.Currencies.ListCurrencies;

public static class ListCurrenciesEndpoint
{
    [WolverineGet("/currencies")]
    public static Task<CurrencyList> List(
        IMessageBus bus,
        CancellationToken cancellationToken,
        string? q = null,
        int size = ListCurrencies.DefaultSize,
        string? after = null,
        bool includeTotal = false) =>
        bus.InvokeAsync<CurrencyList>(new ListCurrencies(q, size, after, includeTotal), cancellationToken);
}
