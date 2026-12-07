using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.Warehouses.ListWarehouses;

public sealed class ListWarehousesHandler(IRequestContext context, InventoryDbContext db, ICommandValidation<ListWarehouses> validation)
    : CommandHandler<InventoryDbContext>(context, db)
{
    [SuppressMessage("Globalization", "CA1309", Justification = "Translated to a SQL comparison in the column collation.")]
    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL prefix match.")]
    public async Task<WarehouseList> Handle(ListWarehouses query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(InventoryPermissions.WarehousesView, cancellationToken);
        await validation.EnsureValidAsync(query, cancellationToken);
        var after = WarehouseCursor.Decode(query.After);
        var canManage = await Permissions.HasAsync(InventoryPermissions.WarehousesManage, cancellationToken);

        var warehouses = Db.Warehouses.AsNoTracking();
        if (query.Status != ListWarehouses.AllStatuses)
        {
            var statusId = query.Status == WarehouseStatuses.Active ? WarehouseStatuses.ActiveValue.Id : WarehouseStatuses.InactiveValue.Id;
            warehouses = warehouses.Where(w => w.StatusId == statusId);
        }

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var prefix = Warehouse.Normalize(query.Q);
            warehouses = warehouses.Where(w => w.NormalizedCode.StartsWith(prefix) || w.NormalizedName.StartsWith(prefix));
        }

        var total = query.IncludeTotal ? await warehouses.CountAsync(cancellationToken) : (int?)null;

        if (after is not null)
        {
            var code = after.Code;
            warehouses = warehouses.Where(w => string.Compare(w.NormalizedCode, code) > 0);
        }

        var rows = await warehouses
            .OrderBy(w => w.NormalizedCode)
            .Take(query.Size + 1)
            .Select(w => new { w.Id, w.Code, w.NormalizedCode, w.Name, w.Address, w.StatusId })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > query.Size;
        var page = hasMore ? rows[..query.Size] : rows;
        var items = page.Select(w => new WarehouseItem(
            w.Id,
            w.Code,
            w.Name,
            w.Address,
            WarehouseStatuses.CodeOf(w.StatusId),
            WarehouseActionRules.For(canManage, w.StatusId == WarehouseStatuses.ActiveValue.Id))).ToList();
        var next = hasMore ? new WarehouseCursor(page[^1].NormalizedCode).Encode() : null;

        return new WarehouseList(items, next, total, new WarehouseListActions(canManage));
    }
}
