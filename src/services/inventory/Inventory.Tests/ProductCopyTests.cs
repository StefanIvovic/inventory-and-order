using Inventory.Api.Persistence;

namespace Inventory.Tests;

public sealed class ProductCopyTests
{
    [Fact]
    public void ANewerVersionReplacesTheCopy()
    {
        var copy = ProductCopy.Create(Guid.NewGuid(), 2, "A-1", "Old", isActive: true);

        Assert.True(copy.Apply(3, "A-1", " New name ", isActive: false));

        Assert.Equal("A-1|New name|NEW NAME|False|3", $"{copy.Sku}|{copy.Name}|{copy.NormalizedName}|{copy.IsActive}|{copy.Version}");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    public void TheSameOrAnOlderVersionIsIgnored(long version)
    {
        var copy = ProductCopy.Create(Guid.NewGuid(), 2, "A-1", "Current", isActive: true);

        Assert.False(copy.Apply(version, "A-1", "Stale", isActive: false));

        Assert.Equal("Current|True|2", $"{copy.Name}|{copy.IsActive}|{copy.Version}");
    }
}
