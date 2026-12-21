using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.Stock.ListStock;

public sealed class ListStockHandler(IRequestContext context, InventoryDbContext db, ICommandValidation<ListStock> validation)
    : CommandHandler<InventoryDbContext>(context, db)
{
    [SuppressMessage("Globalization", "CA1309", Justification = "Translated to a SQL comparison in the column collation.")]
    [SuppressMessage("Globalization", "CA1310", Justification = "Translated to a SQL prefix match.")]
    [SuppressMessage("Globalization", "CA1308", Justification = "Normalized values are upper case, as the stored columns.")]
    public async Task<StockList> Handle(ListStock query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(InventoryPermissions.StockView, cancellationToken);
        await validation.EnsureValidAsync(query, cancellationToken);
        var after = StockCursor.Decode(query.After);
        var canChange = await Permissions.HasAsync(InventoryPermissions.StockManage, cancellationToken);

        var rows =
            from level in Db.StockLevels.AsNoTracking()
            join product in Db.ProductCopies.AsNoTracking() on new { level.TenantId, level.ProductId } equals new { product.TenantId, product.ProductId }
            join warehouse in Db.Warehouses.AsNoTracking() on level.WarehouseId equals warehouse.Id
            join stock in Db.ProductStock.AsNoTracking() on new { level.TenantId, level.ProductId } equals new { stock.TenantId, stock.ProductId }
            select new StockRow
            {
                ProductId = level.ProductId,
                Sku = product.Sku,
                ProductName = product.Name,
                NormalizedName = product.NormalizedName,
                WarehouseId = level.WarehouseId,
                WarehouseCode = warehouse.Code,
                WarehouseStatusId = warehouse.StatusId,
                NormalizedSku = level.NormalizedSku,
                NormalizedWarehouseCode = level.NormalizedWarehouseCode,
                OnHand = level.OnHand,
                Reserved = stock.Reserved,
                Available = stock.OnHand - stock.Reserved,
            };

        if (query.WarehouseId is { } warehouseId)
        {
            rows = rows.Where(r => r.WarehouseId == warehouseId);
        }

        var matching = rows;
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var prefix = Warehouse.Normalize(query.Q);
            matching = rows.Where(r => r.NormalizedSku.StartsWith(prefix))
                .Union(rows.Where(r => r.NormalizedName.StartsWith(prefix)));
        }

        var total = query.IncludeTotal ? await matching.CountAsync(cancellationToken) : (int?)null;
        var page = await PageAsync(rows, after, query, cancellationToken);
        var hasMore = page.Count > query.Size;
        var shown = hasMore ? page[..query.Size] : page;
        var items = shown.Select(r => new StockItem(
            r.ProductId,
            r.Sku,
            r.ProductName,
            r.WarehouseId,
            r.WarehouseCode,
            r.OnHand,
            r.Reserved,
            r.Available,
            new StockItemActions(canChange && r.WarehouseStatusId == WarehouseStatuses.ActiveValue.Id))).ToList();
        var next = hasMore ? new StockCursor(shown[^1].NormalizedSku, shown[^1].NormalizedWarehouseCode).Encode() : null;

        return new StockList(items, next, total, new StockListActions(canChange));
    }

    private static async Task<List<StockRow>> PageAsync(IQueryable<StockRow> rows, StockCursor? after, ListStock query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query.Q))
        {
            return await Keyset(rows, after, query.Size + 1).ToListAsync(cancellationToken);
        }

        var prefix = Warehouse.Normalize(query.Q);
        var bySku = Keyset(rows.Where(r => r.NormalizedSku.StartsWith(prefix)), after, query.Size + 1);
        var byName = Keyset(rows.Where(r => r.NormalizedName.StartsWith(prefix)), after, query.Size + 1);
        return await bySku.Union(byName)
            .OrderBy(r => r.NormalizedSku)
            .ThenBy(r => r.NormalizedWarehouseCode)
            .Take(query.Size + 1)
            .ToListAsync(cancellationToken);
    }

    private static IQueryable<StockRow> Keyset(IQueryable<StockRow> rows, StockCursor? after, int take)
    {
        if (after is not null)
        {
            var sku = after.Sku;
            var code = after.Warehouse;
            rows = rows.Where(r => EF.Functions.GreaterThan(
                ValueTuple.Create(r.NormalizedSku, r.NormalizedWarehouseCode),
                ValueTuple.Create(sku, code)));
        }

        return rows.OrderBy(r => r.NormalizedSku).ThenBy(r => r.NormalizedWarehouseCode).Take(take);
    }

    private sealed class StockRow
    {
        public Guid ProductId { get; init; }

        public string Sku { get; init; } = string.Empty;

        public string ProductName { get; init; } = string.Empty;

        public string NormalizedName { get; init; } = string.Empty;

        public Guid WarehouseId { get; init; }

        public string WarehouseCode { get; init; } = string.Empty;

        public Guid WarehouseStatusId { get; init; }

        public string NormalizedSku { get; init; } = string.Empty;

        public string NormalizedWarehouseCode { get; init; } = string.Empty;

        public long OnHand { get; init; }

        public long Reserved { get; init; }

        public long Available { get; init; }
    }
}
