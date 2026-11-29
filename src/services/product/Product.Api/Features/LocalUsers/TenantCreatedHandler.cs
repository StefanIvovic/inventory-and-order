using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Messaging;
using Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Persistence;
using Wolverine;

namespace Product.Api.Features.LocalUsers;

public sealed class TenantCreatedHandler(IEventContext context, ProductDbContext db) : MessageHandler<ProductDbContext>(context, db)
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

        if (await Db.RoleAssignments.AnyAsync(a => a.UserId == adminId && a.Role == ProductRoles.Administrator, cancellationToken))
        {
            return [];
        }

        Db.RoleAssignments.Add(RoleAssignment.Create(adminId, ProductRoles.Administrator, Clock.GetUtcNow()));
        return [new PermissionAssignmentsChanged(Tenant.TenantId, adminId)];
    }
}
