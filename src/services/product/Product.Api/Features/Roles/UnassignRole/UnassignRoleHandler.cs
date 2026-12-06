using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Messaging;
using BuildingBlocks.Validation;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Persistence;
using Product.Api.Users;
using Wolverine;

namespace Product.Api.Features.Roles.UnassignRole;

public sealed class UnassignRoleHandler(IRequestContext context, ProductDbContext db, ICommandValidation<UnassignRole> validation)
    : CommandHandler<ProductDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(UnassignRole command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(ProductPermissions.RolesAssign, cancellationToken);
        await validation.EnsureValidAsync(command, cancellationToken);

        var user = await TenantUsers.FindStaffAsync(Db, Tenant, command.UserId, cancellationToken);
        if (user.UserId == User.UserId && command.Role == ProductRoles.Administrator)
        {
            throw UserErrors.CannotRemoveOwnAdministrator();
        }

        var assignment = await Db.RoleAssignments.SingleOrDefaultAsync(a => a.UserId == user.UserId && a.Role == command.Role, cancellationToken);
        if (assignment is null)
        {
            return [];
        }

        Db.RoleAssignments.Remove(assignment);
        return [new PermissionAssignmentsChanged(Tenant.TenantId, user.UserId)];
    }
}
