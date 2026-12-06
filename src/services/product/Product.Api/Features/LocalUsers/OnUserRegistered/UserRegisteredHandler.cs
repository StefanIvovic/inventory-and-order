using BuildingBlocks.Core.Handlers;
using Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Product.Api.Persistence;

namespace Product.Api.Features.LocalUsers.OnUserRegistered;

public sealed class UserRegisteredHandler(IEventContext context, ProductDbContext db) : MessageHandler<ProductDbContext>(context, db)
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
