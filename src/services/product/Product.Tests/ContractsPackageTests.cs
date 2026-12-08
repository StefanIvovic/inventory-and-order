using System.Reflection;
using System.Text.RegularExpressions;
using Wolverine.Attributes;

namespace Product.Tests;

public sealed partial class ContractsPackageTests
{
    private static readonly Assembly Contracts = Assembly.Load("Product.Contracts");

    [Fact]
    public void ContractsReferenceOnlyTheBaseLibraryAndWolverineForTheirIdentity()
    {
        var references = Contracts.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.All(references, name => Assert.True(name is "netstandard" or "Wolverine" || name.StartsWith("System", StringComparison.Ordinal), name));
    }

    [Fact]
    public void ContractsHoldExactlyTheFourProductEventsWithVersionedIdentities()
    {
        var identities = Contracts.GetExportedTypes()
            .Select(t => t.GetCustomAttribute<MessageIdentityAttribute>()?.Alias)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(
            ["product.product-archived.v1", "product.product-created.v1", "product.product-restored.v1", "product.product-updated.v1"],
            identities);
        Assert.All(identities, identity => Assert.Matches(IdentityFormat(), identity!));
    }

    [Fact]
    public void EachEventCarriesTheProductVersion()
    {
        var events = Contracts.GetExportedTypes().Where(t => t.GetCustomAttribute<MessageIdentityAttribute>() is not null).ToList();

        Assert.Equal(4, events.Count);
        Assert.All(events, type => Assert.Equal(typeof(long), type.GetProperty("Version")?.PropertyType));
    }

    [GeneratedRegex(@"^[a-z][a-z0-9]*\.[a-z][a-z0-9-]*\.v[1-9][0-9]*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentityFormat();
}
