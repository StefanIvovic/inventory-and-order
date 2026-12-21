using Order.Api.Persistence;

namespace Order.Tests;

public sealed class ProductCopyTests
{
    [Fact]
    public void ANewerProductEventReplacesTheFieldsAndAnOlderOneIsIgnored()
    {
        var copy = ProductCopy.Unknown(Guid.NewGuid());

        Assert.True(copy.ApplyProduct("A-1", "Lamp", 10m, "EUR", true, 2));
        Assert.False(copy.ApplyProduct("A-2", "Old lamp", 9m, "USD", false, 2));
        Assert.False(copy.ApplyProduct("A-0", "Older lamp", 8m, "USD", false, 1));

        Assert.Equal("A-1|Lamp|10|EUR|True|2", $"{copy.Sku}|{copy.Name}|{copy.Price}|{copy.Currency}|{copy.IsActive}|{copy.Version}");
    }

    [Fact]
    public void AvailabilityHasItsOwnVersion()
    {
        var copy = ProductCopy.Unknown(Guid.NewGuid());
        copy.ApplyProduct("A-1", "Lamp", 10m, "EUR", true, 7);

        Assert.True(copy.ApplyAvailability(5, 1));
        Assert.False(copy.ApplyAvailability(9, 1));
        Assert.True(copy.ApplyAvailability(3, 4));

        Assert.Equal("3|4|7", $"{copy.Available}|{copy.StockVersion}|{copy.Version}");
    }

    [Theory]
    [InlineData(true, true, 2, 2, true)]
    [InlineData(true, true, 2, 3, false)]
    [InlineData(true, false, 5, 1, false)]
    [InlineData(false, true, 5, 1, false)]
    public void OrderableMeansKnownActiveAndEnoughAvailable(bool known, bool active, long available, int quantity, bool expected)
    {
        var copy = ProductCopy.Unknown(Guid.NewGuid());
        if (known)
        {
            copy.ApplyProduct("A-1", "Lamp", 10m, "EUR", active, 1);
        }

        copy.ApplyAvailability(available, 1);

        Assert.Equal(expected, copy.IsOrderable(quantity));
    }
}
