using BuildingBlocks.Core.Tenancy;

namespace Inventory.Api.Features.LocalUsers;

public static class IdentityEventTenant
{
    public static void EnsureMatches(ITenantContext tenant, string payloadTenantId, string message)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        if (string.IsNullOrWhiteSpace(tenant.TenantId) || !string.Equals(tenant.TenantId, payloadTenantId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"{message} names tenant '{payloadTenantId}' but arrived for tenant '{tenant.TenantId}'.");
        }
    }
}
