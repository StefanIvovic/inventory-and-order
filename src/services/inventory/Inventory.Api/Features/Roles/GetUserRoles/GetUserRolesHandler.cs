using BuildingBlocks.Core.Handlers;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Inventory.Api.Users;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.Roles.GetUserRoles;

public sealed class GetUserRolesHandler(IRequestContext context, InventoryDbContext db) : CommandHandler<InventoryDbContext>(context, db)
{
    public async Task<UserRoles> Handle(GetUserRoles query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(InventoryPermissions.RolesAssign, cancellationToken);

        var user = await TenantUsers.FindStaffAsync(Db, Tenant, query.UserId, cancellationToken);
        var roles = await Db.RoleAssignments.AsNoTracking()
            .Where(a => a.UserId == user.UserId)
            .OrderBy(a => a.Role)
            .Select(a => a.Role)
            .ToListAsync(cancellationToken);

        return new UserRoles(user.UserId, user.Email, roles, new StaffRoleActions(!user.IsDisabled));
    }
}
