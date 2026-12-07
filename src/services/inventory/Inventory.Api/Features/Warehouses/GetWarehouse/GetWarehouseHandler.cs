using BuildingBlocks.Core.Handlers;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.Warehouses.GetWarehouse;

public sealed class GetWarehouseHandler(IRequestContext context, InventoryDbContext db) : CommandHandler<InventoryDbContext>(context, db)
{
    public async Task<WarehouseItem> Handle(GetWarehouse query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await Permissions.EnsureAsync(InventoryPermissions.WarehousesView, cancellationToken);
        var warehouse = await Db.Warehouses.AsNoTracking().SingleOrDefaultAsync(w => w.Id == query.Id, cancellationToken)
            ?? throw WarehouseErrors.NotFound();
        var canManage = await Permissions.HasAsync(InventoryPermissions.WarehousesManage, cancellationToken);
        return WarehouseItem.From(warehouse, canManage);
    }
}
