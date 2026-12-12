using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.Roles.ListStaff;

public sealed class ListStaffHandler(IRequestContext context, InventoryDbContext db, ICommandValidation<ListStaff> validation)
    : CommandHandler<InventoryDbContext>(context, db)
{
    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL prefix match.")]
    public async Task<StaffList> Handle(ListStaff query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(InventoryPermissions.RolesAssign, cancellationToken);
        await validation.EnsureValidAsync(query, cancellationToken);
        var after = StaffCursor.Decode(query.After);

        var tenantId = Tenant.TenantId;
        var staff = Db.LocalUsers.AsNoTracking()
            .Where(u => u.TenantId == tenantId && u.UserType == EF.Constant(LocalUser.Staff) && !u.IsDisabled);
        if (query.Role is { } role)
        {
            staff = staff.Where(u => Db.RoleAssignments.Any(a => a.TenantId == u.TenantId && a.UserId == u.UserId && a.Role == role));
        }

        var total = query.IncludeTotal ? await TotalAsync(staff, query.Q, cancellationToken) : (int?)null;

        var take = query.Size + 1;
        var rows = new List<StaffRow>();
        if (after?.Email is not null || after is null)
        {
            var withEmail = staff.Where(u => u.NormalizedEmail != null);
            if (!string.IsNullOrWhiteSpace(query.Q))
            {
                var prefix = LocalUser.Normalize(query.Q);
                withEmail = withEmail.Where(u => u.NormalizedEmail!.StartsWith(prefix));
            }

            if (after?.Email is { } email)
            {
                var id = after.Id;
                withEmail = withEmail.Where(u => EF.Functions.GreaterThan(
                    ValueTuple.Create(u.NormalizedEmail!, u.UserId),
                    ValueTuple.Create(email, id)));
            }

            rows.AddRange(await Rows(withEmail.OrderBy(u => u.NormalizedEmail).ThenBy(u => u.UserId), take).ToListAsync(cancellationToken));
        }

        if (rows.Count < take && string.IsNullOrWhiteSpace(query.Q))
        {
            var withoutEmail = staff.Where(u => u.NormalizedEmail == null);
            if (after is { Email: null })
            {
                var id = after.Id;
                withoutEmail = withoutEmail.Where(u => u.UserId > id);
            }

            rows.AddRange(await Rows(withoutEmail.OrderBy(u => u.UserId), take - rows.Count).ToListAsync(cancellationToken));
        }

        var hasMore = rows.Count > query.Size;
        var page = hasMore ? rows[..query.Size] : rows;
        var items = page.Select(r => new StaffMember(r.Id, r.Email, r.Roles, new StaffRoleActions(true))).ToList();
        var next = hasMore ? new StaffCursor(page[^1].NormalizedEmail, page[^1].Id).Encode() : null;
        return new StaffList(items, next, total);
    }

    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL prefix match.")]
    private static Task<int> TotalAsync(IQueryable<LocalUser> staff, string? q, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return staff.CountAsync(cancellationToken);
        }

        var prefix = LocalUser.Normalize(q);
        return staff.CountAsync(u => u.NormalizedEmail != null && u.NormalizedEmail.StartsWith(prefix), cancellationToken);
    }

    private IQueryable<StaffRow> Rows(IQueryable<LocalUser> users, int take) =>
        users.Take(take).Select(u => new StaffRow
        {
            Id = u.UserId,
            Email = u.Email,
            NormalizedEmail = u.NormalizedEmail,
            Roles = Db.RoleAssignments.Where(a => a.TenantId == u.TenantId && a.UserId == u.UserId).OrderBy(a => a.Role).Select(a => a.Role).ToList(),
        });

    private sealed class StaffRow
    {
        public Guid Id { get; init; }

        public string? Email { get; init; }

        public string? NormalizedEmail { get; init; }

        public List<string> Roles { get; init; } = [];
    }
}
