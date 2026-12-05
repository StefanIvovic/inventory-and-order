using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Messaging;
using Identity.Contracts;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Inventory.Api.Features.LocalUsers.OnTenantCreated;

public sealed class TenantCreatedHandler(IEventContext context, InventoryDbContext db) : MessageHandler<InventoryDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(TenantCreated message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        IdentityEventTenant.EnsureMatches(Tenant, message.TenantId, nameof(TenantCreated));
        var adminId = message.AdminUserId;

        var user = await Db.LocalUsers.SingleOrDefaultAsync(u => u.UserId == adminId, cancellationToken);
        if (user is null)
        {
            Db.LocalUsers.Add(LocalUser.Admin(adminId));
        }
        else
        {
            user.MarkStaff();
        }

        if (await Db.RoleAssignments.AnyAsync(a => a.UserId == adminId && a.Role == InventoryRoles.Manager, cancellationToken))
        {
            return [];
        }

        Db.RoleAssignments.Add(RoleAssignment.Create(adminId, InventoryRoles.Manager, Clock.GetUtcNow()));
        return [new PermissionAssignmentsChanged(Tenant.TenantId, adminId)];
    }
}
