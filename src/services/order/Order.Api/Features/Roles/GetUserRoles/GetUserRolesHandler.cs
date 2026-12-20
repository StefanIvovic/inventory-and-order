using BuildingBlocks.Core.Handlers;
using Order.Api.Authorization;
using Order.Api.Persistence;
using Order.Api.Users;
using Microsoft.EntityFrameworkCore;

namespace Order.Api.Features.Roles.GetUserRoles;

public sealed class GetUserRolesHandler(IRequestContext context, OrderDbContext db) : CommandHandler<OrderDbContext>(context, db)
{
    public async Task<UserRoles> Handle(GetUserRoles query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(OrderPermissions.RolesAssign, cancellationToken);

        var user = await TenantUsers.FindStaffAsync(Db, Tenant, query.UserId, cancellationToken);
        var roles = await Db.RoleAssignments.AsNoTracking()
            .Where(a => a.UserId == user.UserId)
            .OrderBy(a => a.Role)
            .Select(a => a.Role)
            .ToListAsync(cancellationToken);

        return new UserRoles(user.UserId, user.Email, roles, new StaffRoleActions(!user.IsDisabled));
    }
}
