using BuildingBlocks.Core.Handlers;
using Product.Api.Authorization;
using Product.Api.Persistence;
using Product.Api.Users;
using Microsoft.EntityFrameworkCore;

namespace Product.Api.Features.Roles.GetUserRoles;

public sealed class GetUserRolesHandler(IRequestContext context, ProductDbContext db) : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<UserRoles> Handle(GetUserRoles query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(ProductPermissions.RolesAssign, cancellationToken);

        var user = await TenantUsers.FindStaffAsync(Db, Tenant, query.UserId, cancellationToken);
        var roles = await Db.RoleAssignments.AsNoTracking()
            .Where(a => a.UserId == user.UserId)
            .OrderBy(a => a.Role)
            .Select(a => a.Role)
            .ToListAsync(cancellationToken);

        return new UserRoles(user.UserId, user.Email, roles, new StaffRoleActions(!user.IsDisabled));
    }
}
