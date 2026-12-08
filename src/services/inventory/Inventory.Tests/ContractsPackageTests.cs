using System.Reflection;
using System.Text.RegularExpressions;
using Wolverine.Attributes;

namespace Inventory.Tests;

public sealed partial class ContractsPackageTests
{
    private static readonly Assembly Contracts = Assembly.Load("Inventory.Contracts");

    [Fact]
    public void ContractsReferenceOnlyTheBaseLibraryAndWolverineForTheirIdentity()
    {
        var references = Contracts.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.All(references, name => Assert.True(name is "netstandard" or "Wolverine" || name.StartsWith("System", StringComparison.Ordinal), name));
    }

    [Fact]
    public void ContractsHoldExactlyTheInventoryEventsWithVersionedIdentities()
    {
        var identities = Contracts.GetExportedTypes()
            .Select(t => t.GetCustomAttribute<MessageIdentityAttribute>()?.Alias)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(["inventory.stock-changed.v1"], identities);
        Assert.All(identities, identity => Assert.Matches(IdentityFormat(), identity!));
    }

    [GeneratedRegex(@"^[a-z][a-z0-9]*\.[a-z][a-z0-9-]*\.v[1-9][0-9]*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentityFormat();
}
