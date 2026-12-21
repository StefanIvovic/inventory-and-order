using BuildingBlocks.Core.Tenancy;

namespace Inventory.Api.Features.Reservations;

public static class ReservationTenant
{
    public static string Require(ITenantContext tenant, string messageTenantId, string message)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        if (string.IsNullOrWhiteSpace(tenant.TenantId) || !string.Equals(tenant.TenantId, messageTenantId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{message} names tenant '{messageTenantId}' but arrived for tenant '{tenant.TenantId}'.");
        }

        return tenant.TenantId;
    }
}
