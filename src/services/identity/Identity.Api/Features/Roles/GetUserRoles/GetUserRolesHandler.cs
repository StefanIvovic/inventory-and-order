using BuildingBlocks.Core.Handlers;
using Identity.Api.Authorization;
using Identity.Api.Persistence;
using Identity.Api.Users;
using Microsoft.EntityFrameworkCore;

namespace Identity.Api.Features.Roles.GetUserRoles;

public sealed class GetUserRolesHandler(IRequestContext context, IdentityDbContext db) : CommandHandler<IdentityDbContext>(context, db)
{
    public async Task<UserRoles> Handle(GetUserRoles query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(IdentityPermissions.RolesAssign, cancellationToken);

        var user = await TenantUsers.FindAsync(Db, Tenant, query.UserId, cancellationToken);
        var roles = await Db.RoleAssignments.AsNoTracking()
            .Where(a => a.UserId == user.Id)
            .OrderBy(a => a.Role)
            .Select(a => a.Role)
            .ToListAsync(cancellationToken);

        return new UserRoles(user.Id, user.Email, roles, new StaffRoleActions(!user.IsDisabled));
    }
}
