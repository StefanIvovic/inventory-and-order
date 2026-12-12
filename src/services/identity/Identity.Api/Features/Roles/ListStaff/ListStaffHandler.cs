using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Identity.Api.Authorization;
using Identity.Api.Persistence;
using Identity.Api.Users;
using Microsoft.EntityFrameworkCore;

namespace Identity.Api.Features.Roles.ListStaff;

public sealed class ListStaffHandler(IRequestContext context, IdentityDbContext db, ICommandValidation<ListStaff> validation)
    : CommandHandler<IdentityDbContext>(context, db)
{
    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL prefix match.")]
    public async Task<StaffList> Handle(ListStaff query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(IdentityPermissions.RolesAssign, cancellationToken);
        await validation.EnsureValidAsync(query, cancellationToken);
        var after = StaffCursor.Decode(query.After);

        var tenantId = Tenant.TenantId;
        var users = Db.Users.AsNoTracking()
            .Where(u => u.TenantId == tenantId && u.UserTypeId == EF.Constant(UserTypes.StaffValue.Id) && u.DisabledAt == null);

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var prefix = query.Q.Trim().ToUpperInvariant();
            users = users.Where(u => u.NormalizedEmail!.StartsWith(prefix));
        }

        if (query.Role is { } role)
        {
            users = users.Where(u => Db.RoleAssignments.Any(a => a.UserId == u.Id && a.Role == role));
        }

        var total = query.IncludeTotal ? await users.CountAsync(cancellationToken) : (int?)null;

        if (after is { Email: { } email })
        {
            var id = after.Id;
            users = users.Where(u => EF.Functions.GreaterThan(ValueTuple.Create(u.NormalizedEmail!, u.Id), ValueTuple.Create(email, id)));
        }

        var rows = await users
            .OrderBy(u => u.NormalizedEmail)
            .ThenBy(u => u.Id)
            .Take(query.Size + 1)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.NormalizedEmail,
                Roles = Db.RoleAssignments.Where(a => a.UserId == u.Id).OrderBy(a => a.Role).Select(a => a.Role).ToList(),
            })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > query.Size;
        var page = hasMore ? rows[..query.Size] : rows;
        var items = page.Select(u => new StaffMember(u.Id, u.Email, u.Roles, new StaffRoleActions(true))).ToList();
        var next = hasMore ? new StaffCursor(page[^1].NormalizedEmail!, page[^1].Id).Encode() : null;
        return new StaffList(items, next, total);
    }
}
