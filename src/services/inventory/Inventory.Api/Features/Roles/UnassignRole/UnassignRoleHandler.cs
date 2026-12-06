using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Messaging;
using BuildingBlocks.Validation;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Inventory.Api.Users;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Inventory.Api.Features.Roles.UnassignRole;

public sealed class UnassignRoleHandler(IRequestContext context, InventoryDbContext db, ICommandValidation<UnassignRole> validation)
    : CommandHandler<InventoryDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(UnassignRole command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(InventoryPermissions.RolesAssign, cancellationToken);
        await validation.EnsureValidAsync(command, cancellationToken);

        var user = await TenantUsers.FindStaffAsync(Db, Tenant, command.UserId, cancellationToken);
        if (user.UserId == User.UserId && command.Role == InventoryRoles.Manager)
        {
            throw UserErrors.CannotRemoveOwnManager();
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
