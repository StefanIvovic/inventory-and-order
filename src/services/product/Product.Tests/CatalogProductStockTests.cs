using Product.Api.Persistence;

namespace Product.Tests;

public sealed class CatalogProductStockTests
{
    [Fact]
    public void ANewerStockVersionReplacesTheAvailableAndAnOlderOneIsIgnored()
    {
        var product = CatalogProduct.Create("A", "Lamp", null, "EUR", 1m, DateTimeOffset.UnixEpoch);

        Assert.True(product.ApplyStock(5, 1));
        Assert.False(product.ApplyStock(3, 1));
        Assert.True(product.ApplyStock(0, 3));
        Assert.False(product.ApplyStock(9, 2));

        Assert.Equal("0|3|1", $"{product.Available}|{product.StockVersion}|{product.Version}");
    }

    [Fact]
    public void ANewProductHasNothingAvailable()
    {
        var product = CatalogProduct.Create("A", "Lamp", null, "EUR", 1m, DateTimeOffset.UnixEpoch);

        Assert.Equal("0|0", $"{product.Available}|{product.StockVersion}");
    }
}
