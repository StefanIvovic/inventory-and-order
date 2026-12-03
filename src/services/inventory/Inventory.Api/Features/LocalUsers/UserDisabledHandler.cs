using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Messaging;
using Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Inventory.Api.Persistence;
using Wolverine;

namespace Inventory.Api.Features.LocalUsers;

public sealed class UserDisabledHandler(IEventContext context, InventoryDbContext db) : MessageHandler<InventoryDbContext>(context, db)
{
    public async Task<OutgoingMessages> Handle(UserDisabled message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        IdentityEventTenant.EnsureMatches(Tenant, message.TenantId, nameof(UserDisabled));

        var user = await Db.LocalUsers.SingleOrDefaultAsync(u => u.UserId == message.UserId, cancellationToken);
        if (user is null)
        {
            Db.LocalUsers.Add(LocalUser.Disabled(message.UserId));
        }
        else
        {
            user.Disable();
        }

        return [new PermissionAssignmentsChanged(Tenant.TenantId, message.UserId)];
    }
}
