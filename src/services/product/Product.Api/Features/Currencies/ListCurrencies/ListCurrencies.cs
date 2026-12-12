using System.Text.Json.Serialization;
using BuildingBlocks.Validation;
using FluentValidation;
using Product.Api.Persistence;

namespace Product.Api.Features.Currencies.ListCurrencies;

public sealed record ListCurrencies(string? Q = null, int Size = ListCurrencies.DefaultSize, string? After = null, bool IncludeTotal = false)
{
    public const int DefaultSize = 25;
    public const int MaxSize = 100;
}

public sealed record CurrencyActions(bool CanRemove, bool CanSetDefault);

public sealed record CurrencyItem(string Code, string Name, int MinorUnits, bool IsDefault, CurrencyActions Actions);

public sealed record CurrencyName(string Code, string Name);

public sealed record CurrencyListActions(bool CanAdd);

public sealed record CurrencyList(
    IReadOnlyList<CurrencyItem> Items,
    string? NextCursor,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Total,
    CurrencyName? DefaultCurrency,
    CurrencyListActions Actions);

public sealed class ListCurrenciesValidator : CommandValidator<ListCurrencies>
{
    public ListCurrenciesValidator()
    {
        RuleFor(x => x.Size).InclusiveBetween(1, ListCurrencies.MaxSize);
        RuleFor(x => x.Q).MaximumLength(TenantCurrency.NameMaxLength);
    }
}
