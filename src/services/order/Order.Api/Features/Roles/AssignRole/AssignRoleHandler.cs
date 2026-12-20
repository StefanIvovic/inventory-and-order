using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Messaging;
using BuildingBlocks.Validation;
using Order.Api.Authorization;
using Order.Api.Persistence;
using Order.Api.Users;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Order.Api.Features.Roles.AssignRole;

public sealed class AssignRoleHandler(IRequestContext context, OrderDbContext db, ICommandValidation<AssignRole> validation)
    : CommandHandler<OrderDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(AssignRole command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(OrderPermissions.RolesAssign, cancellationToken);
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
