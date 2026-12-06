using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Messaging;
using BuildingBlocks.Validation;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Inventory.Api.Users;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Inventory.Api.Features.Roles.AssignRole;

public sealed class AssignRoleHandler(IRequestContext context, InventoryDbContext db, ICommandValidation<AssignRole> validation)
    : CommandHandler<InventoryDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(AssignRole command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(InventoryPermissions.RolesAssign, cancellationToken);
        await validation.EnsureValidAsync(command, cancellationToken);

        var user = await TenantUsers.FindStaffAsync(Db, Tenant, command.UserId, cancellationToken);
        if (user.IsDisabled)
        {
            throw UserErrors.UserDisabled();
        }

        if (await Db.RoleAssignments.AnyAsync(a => a.UserId == user.UserId && a.Role == command.Role, cancellationToken))
        {
            return [];
        }

        Db.RoleAssignments.Add(RoleAssignment.Create(user.UserId, command.Role, Clock.GetUtcNow()));
        return [new PermissionAssignmentsChanged(Tenant.TenantId, user.UserId)];
    }
}
