using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.Core.Errors;
using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.Stock.ListStockEntries;

public sealed class ListStockEntriesHandler(IRequestContext context, InventoryDbContext db, ICommandValidation<ListStockEntries> validation)
    : CommandHandler<InventoryDbContext>(context, db)
{
    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL prefix match.")]
    public async Task<StockEntryList> Handle(ListStockEntries query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(InventoryPermissions.StockView, cancellationToken);
        await validation.EnsureValidAsync(query, cancellationToken);
        var after = StockEntryCursor.Decode(query.After);

        if (!await Db.StockLevels.AnyAsync(l => l.ProductId == query.ProductId && l.WarehouseId == query.WarehouseId, cancellationToken))
        {
            throw new NotFoundException("stock");
        }

        var entries = Db.StockEntries.AsNoTracking().Where(e => e.ProductId == query.ProductId && e.WarehouseId == query.WarehouseId);
        if (query.Kind is { } kind)
        {
            var kindId = StockEntryKinds.Type.Values.Single(v => v.Code == kind).Id;
            entries = entries.Where(e => e.KindId == kindId);
        }

        if (query.Reason is { } reason)
        {
            var reasonId = AdjustmentReasons.Find(reason)!.Id;
            entries = entries.Where(e => e.ReasonId == reasonId);
        }

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var prefix = LocalUser.Normalize(query.Q);
            entries = entries.Where(e => Db.LocalUsers.Any(u => u.TenantId == e.TenantId && u.UserId == e.UserId && u.NormalizedEmail!.StartsWith(prefix)));
        }

        var total = query.IncludeTotal ? await entries.CountAsync(cancellationToken) : (int?)null;

        if (after is not null)
        {
            var sequence = after.Sequence;
            entries = entries.Where(e => e.Sequence < sequence);
        }

        var rows = await (
            from entry in entries
            join user in Db.LocalUsers.AsNoTracking() on new { entry.TenantId, entry.UserId } equals new { user.TenantId, user.UserId } into users
            from user in users.DefaultIfEmpty()
            orderby entry.Sequence descending
            select new { entry.Id, entry.Sequence, entry.CreatedAt, entry.KindId, entry.Quantity, entry.ReasonId, entry.OnHandAfter, Email = user == null ? null : user.Email })
            .Take(query.Size + 1)
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > query.Size;
        var page = hasMore ? rows[..query.Size] : rows;
        var items = page.Select(r => new StockEntryItem(
            r.Id,
            r.CreatedAt,
            CodeOf(StockEntryKinds.Type, r.KindId),
            r.Quantity,
            r.ReasonId is { } reasonId ? CodeOf(AdjustmentReasons.Type, reasonId) : null,
            r.OnHandAfter,
            r.Email)).ToList();
        var next = hasMore ? new StockEntryCursor(page[^1].Sequence).Encode() : null;
        return new StockEntryList(items, next, total);
    }

    private static string CodeOf(BuildingBlocks.Lookups.LookupTypeDefinition type, Guid id) => type.Values.Single(v => v.Id == id).Code;
}
