using Order.Api.Carts;
using Order.Api.Persistence;

namespace Order.Tests;

public sealed class CartTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TheFirstLineSetsTheCurrency()
    {
        var cart = Cart.Empty(Guid.NewGuid(), Now);
        var product = Guid.NewGuid();

        cart.Add(product, 2, "EUR", Now.AddMinutes(1));

        Assert.Equal("EUR", cart.Currency);
        Assert.Equal(Now.AddMinutes(1), cart.UpdatedAt);
        Assert.Equal($"{product}|2|{Now.AddMinutes(1):O}", Describe(cart));
    }

    [Fact]
    public void AddingAProductAgainGrowsItsLine()
    {
        var cart = Cart.Empty(Guid.NewGuid(), Now);
        var product = Guid.NewGuid();

        cart.Add(product, 2, "EUR", Now);
        cart.Add(product, 3, "EUR", Now.AddMinutes(1));

        Assert.Equal($"{product}|5|{Now:O}", Describe(cart));
        Assert.Equal(5, cart.QuantityOf(product));
    }

    [Fact]
    public void SettingAQuantityReplacesItOrAddsTheLine()
    {
        var cart = Cart.Empty(Guid.NewGuid(), Now);
        var product = Guid.NewGuid();

        cart.Set(product, 4, "EUR", Now);
        cart.Set(product, 1, "EUR", Now.AddMinutes(1));

        Assert.Equal($"{product}|1|{Now:O}", Describe(cart));
    }

    [Fact]
    public void AnotherCurrencyIsRefusedNamingTheCartsCurrency()
    {
        var cart = Cart.Empty(Guid.NewGuid(), Now);
        cart.Add(Guid.NewGuid(), 1, "EUR", Now);

        var error = Assert.Throws<CartCurrencyException>(() => cart.Add(Guid.NewGuid(), 1, "USD", Now));
        Assert.Throws<CartCurrencyException>(() => cart.Set(Guid.NewGuid(), 1, "USD", Now));

        Assert.Equal(CartErrors.CartCurrency, error.Code);
        Assert.Equal("EUR", error.Currency);
        Assert.Single(cart.Lines);
    }

    [Fact]
    public void RemovingTheLastLineClearsTheCurrency()
    {
        var cart = Cart.Empty(Guid.NewGuid(), Now);
        var lamp = Guid.NewGuid();
        var desk = Guid.NewGuid();
        cart.Add(lamp, 1, "EUR", Now);
        cart.Add(desk, 1, "EUR", Now);

        Assert.True(cart.Remove(lamp, Now));
        Assert.Equal("EUR", cart.Currency);
        Assert.True(cart.Remove(desk, Now.AddMinutes(2)));
        Assert.False(cart.Remove(desk, Now.AddMinutes(3)));

        Assert.Null(cart.Currency);
        Assert.Empty(cart.Lines);
        Assert.Equal(Now.AddMinutes(2), cart.UpdatedAt);
        cart.Add(lamp, 1, "USD", Now);
        Assert.Equal("USD", cart.Currency);
    }

    [Fact]
    public void ClearingEmptiesTheCart()
    {
        var cart = Cart.Empty(Guid.NewGuid(), Now);
        cart.Add(Guid.NewGuid(), 1, "EUR", Now);

        cart.Clear(Now.AddMinutes(1));

        Assert.Empty(cart.Lines);
        Assert.Null(cart.Currency);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    public void AQuantityOutside1To999IsRefused(int quantity)
    {
        var cart = Cart.Empty(Guid.NewGuid(), Now);

        Assert.Throws<ArgumentOutOfRangeException>(() => cart.Set(Guid.NewGuid(), quantity, "EUR", Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => cart.Add(Guid.NewGuid(), quantity, "EUR", Now));
        Assert.Empty(cart.Lines);
        Assert.Null(cart.Currency);
    }

    [Fact]
    public void AddingPast999IsRefusedAndKeepsTheLine()
    {
        var cart = Cart.Empty(Guid.NewGuid(), Now);
        var product = Guid.NewGuid();
        cart.Add(product, 600, "EUR", Now);

        Assert.Throws<ArgumentOutOfRangeException>(() => cart.Add(product, 400, "EUR", Now));

        Assert.Equal(600, cart.QuantityOf(product));
        Assert.Equal(999, CartLine.MaxQuantity);
    }

    private static string Describe(Cart cart) =>
        string.Join(",", cart.Lines.Select(line => $"{line.ProductId}|{line.Quantity}|{line.AddedAt:O}"));
}
