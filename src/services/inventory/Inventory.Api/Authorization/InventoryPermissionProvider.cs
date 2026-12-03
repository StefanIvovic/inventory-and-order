using BuildingBlocks.Core.Identity;
using BuildingBlocks.Core.Permissions;
using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Authorization;

public sealed class InventoryPermissionProvider(InventoryDbContext db) : IPermissionProvider
{
    private static readonly IReadOnlySet<string> None = new HashSet<string>();

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(ICurrentUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.TenantId is not { } tenantId || user.UserType != UserType.Staff)
        {
            return None;
        }

        var activeStaff = await db.LocalUsers.AnyAsync(
            u => u.TenantId == tenantId && u.UserId == user.UserId && u.UserType == LocalUser.Staff && !u.IsDisabled,
            cancellationToken);
        if (!activeStaff)
        {
            return None;
        }

        var roles = await db.RoleAssignments
            .Where(a => a.TenantId == tenantId && a.UserId == user.UserId)
            .Select(a => a.Role)
            .ToListAsync(cancellationToken);

        return roles.SelectMany(InventoryRoles.PermissionsOf).ToHashSet(StringComparer.Ordinal);
    }
}
