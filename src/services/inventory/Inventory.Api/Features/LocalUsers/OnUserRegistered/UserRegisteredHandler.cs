using BuildingBlocks.Core.Handlers;
using Identity.Contracts;
using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.LocalUsers.OnUserRegistered;

public sealed class UserRegisteredHandler(IEventContext context, InventoryDbContext db) : MessageHandler<InventoryDbContext>(context, db)
{
    public async Task Handle(UserRegistered message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        IdentityEventTenant.EnsureMatches(Tenant, message.TenantId, nameof(UserRegistered));

        var user = await Db.LocalUsers.SingleOrDefaultAsync(u => u.UserId == message.UserId, cancellationToken);
        if (user is null)
        {
            Db.LocalUsers.Add(LocalUser.Registered(message.UserId, message.UserType, message.Email));
        }
        else
        {
            user.Register(message.UserType, message.Email);
        }
    }
}
