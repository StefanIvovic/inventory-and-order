using System.Reflection;
using System.Text.RegularExpressions;
using Identity.Contracts;
using Wolverine.Attributes;

namespace Identity.Tests;

public sealed partial class ContractsIdentityTests
{
    private static readonly Type[] Messages = typeof(TenantCreated).Assembly.GetExportedTypes();

    [Fact]
    public void EveryContractCarriesAVersionedIdentityOwnedByIdentity()
    {
        Assert.All(Messages, type =>
        {
            var identity = type.GetCustomAttribute<MessageIdentityAttribute>()?.Alias;
            Assert.True(identity is not null && IdentityFormat().IsMatch(identity) && identity.StartsWith("identity.", StringComparison.Ordinal), $"{type.Name}: {identity}");
        });
    }

    [Fact]
    public void TheIdentitiesAreExactlyTheThreePublishedEvents()
    {
        var identities = Messages.Select(t => t.GetCustomAttribute<MessageIdentityAttribute>()?.Alias).Order(StringComparer.Ordinal);

        Assert.Equal(["identity.tenant-created.v1", "identity.user-disabled.v1", "identity.user-registered.v1"], identities);
    }

    [GeneratedRegex(@"^[a-z][a-z0-9]*\.[a-z][a-z0-9-]*\.v[1-9][0-9]*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentityFormat();
}
