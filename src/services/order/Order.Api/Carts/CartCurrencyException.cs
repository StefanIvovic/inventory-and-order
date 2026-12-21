using BuildingBlocks.Core.Errors;

namespace Order.Api.Carts;

public sealed class CartCurrencyException(string currency)
    : DomainException(CartErrors.CartCurrency, DomainErrorKind.Rule, $"The cart is in {currency}. Products in another currency need a separate order.")
{
    public string Currency { get; } = currency;
}
