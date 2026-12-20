using BuildingBlocks.Core.Identity;
using BuildingBlocks.Core.Permissions;
using Microsoft.EntityFrameworkCore;
using Order.Api.Persistence;

namespace Order.Api.Authorization;

public sealed class OrderPermissionProvider(OrderDbContext db) : IPermissionProvider
{
    private static readonly IReadOnlySet<string> None = new HashSet<string>();

    public static IReadOnlySet<string> CustomerDefaults { get; } = OrderPermissions.Customer.ToHashSet(StringComparer.Ordinal);

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(ICurrentUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.TenantId is not { } tenantId)
        {
            return None;
        }

        return user.UserType switch
        {
            UserType.Customer => await CustomerPermissionsAsync(tenantId, user.UserId, cancellationToken),
            UserType.Staff => await StaffPermissionsAsync(tenantId, user.UserId, cancellationToken),
            _ => None,
        };
    }

    private async Task<IReadOnlySet<string>> CustomerPermissionsAsync(string tenantId, Guid userId, CancellationToken cancellationToken)
    {
        var disabled = await db.LocalUsers.AnyAsync(
            u => u.TenantId == tenantId && u.UserId == userId && u.IsDisabled,
            cancellationToken);
        return disabled ? None : CustomerDefaults;
    }

    private async Task<IReadOnlySet<string>> StaffPermissionsAsync(string tenantId, Guid userId, CancellationToken cancellationToken)
    {
        var activeStaff = await db.LocalUsers.AnyAsync(
            u => u.TenantId == tenantId && u.UserId == userId && u.UserType == LocalUser.Staff && !u.IsDisabled,
            cancellationToken);
        if (!activeStaff)
        {
            return None;
        }

        var roles = await db.RoleAssignments
            .Where(a => a.TenantId == tenantId && a.UserId == userId)
            .Select(a => a.Role)
            .ToListAsync(cancellationToken);

        return roles.SelectMany(OrderRoles.PermissionsOf).ToHashSet(StringComparer.Ordinal);
    }
}
