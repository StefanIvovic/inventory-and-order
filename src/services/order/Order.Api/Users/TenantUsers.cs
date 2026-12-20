using BuildingBlocks.Core.Tenancy;
using Microsoft.EntityFrameworkCore;
using Order.Api.Persistence;

namespace Order.Api.Users;

public static class TenantUsers
{
    public static async Task<LocalUser> FindStaffAsync(OrderDbContext db, ITenantContext tenant, Guid userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(tenant);
        var tenantId = tenant.TenantId;
        return await db.LocalUsers.SingleOrDefaultAsync(u => u.UserId == userId && u.TenantId == tenantId && u.UserType == LocalUser.Staff, cancellationToken)
            ?? throw UserErrors.NotFound();
    }
}
