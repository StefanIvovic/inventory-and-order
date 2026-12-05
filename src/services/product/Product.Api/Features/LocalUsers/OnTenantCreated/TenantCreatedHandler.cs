using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Messaging;
using Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;
using Product.Api.Persistence;
using Wolverine;

namespace Product.Api.Features.LocalUsers.OnTenantCreated;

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

        await SeedCurrenciesAsync(cancellationToken);

        if (await Db.RoleAssignments.AnyAsync(a => a.UserId == adminId && a.Role == ProductRoles.Administrator, cancellationToken))
        {
            return [];
        }

        Db.RoleAssignments.Add(RoleAssignment.Create(adminId, ProductRoles.Administrator, Clock.GetUtcNow()));
        return [new PermissionAssignmentsChanged(Tenant.TenantId, adminId)];
    }

    private async Task SeedCurrenciesAsync(CancellationToken cancellationToken)
    {
        if (await Db.TenantSettings.AnyAsync(cancellationToken))
        {
            return;
        }

        var existing = await Db.TenantCurrencies.Select(c => c.Code).ToListAsync(cancellationToken);
        var defaults = await Db.DefaultCurrencies.AsNoTracking().ToListAsync(cancellationToken);
        var now = Clock.GetUtcNow();
        foreach (var currency in defaults.Where(d => !existing.Contains(d.Code)))
        {
            Db.TenantCurrencies.Add(TenantCurrency.Create(currency.Code, currency.Name, currency.MinorUnits, now));
        }

        Db.TenantSettings.Add(Persistence.TenantSettings.Create(Persistence.TenantSettings.InitialCurrency));
    }
}
