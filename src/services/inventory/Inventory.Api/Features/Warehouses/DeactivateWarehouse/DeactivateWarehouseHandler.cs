using BuildingBlocks.Core.Handlers;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.Warehouses.DeactivateWarehouse;

public sealed class DeactivateWarehouseHandler(IRequestContext context, InventoryDbContext db)
    : CommandHandler<InventoryDbContext>(context, db)
{
    public async Task Handle(DeactivateWarehouse command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(InventoryPermissions.WarehousesManage, cancellationToken);

        var warehouse = await Db.Warehouses
            .FromSql($"""SELECT * FROM warehouses WHERE "Id" = {command.Id} FOR UPDATE""")
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw WarehouseErrors.NotFound();
        if (!warehouse.IsActive)
        {
            return;
        }

        var holdsStock = await Db.StockLevels.AnyAsync(l => l.WarehouseId == warehouse.Id && l.OnHand > 0, cancellationToken);
        warehouse.Deactivate(holdsStock, Clock.GetUtcNow());
    }
}
