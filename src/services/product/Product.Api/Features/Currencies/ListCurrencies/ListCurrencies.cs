namespace Product.Api.Features.Currencies.ListCurrencies;

public sealed record ListCurrencies;

public sealed record CurrencyActions(bool CanRemove, bool CanSetDefault);

public sealed record CurrencyItem(string Code, string Name, int MinorUnits, bool IsDefault, CurrencyActions Actions);

public sealed record CurrencyListActions(bool CanAdd);

public sealed record CurrencyList(IReadOnlyList<CurrencyItem> Items, CurrencyListActions Actions);
