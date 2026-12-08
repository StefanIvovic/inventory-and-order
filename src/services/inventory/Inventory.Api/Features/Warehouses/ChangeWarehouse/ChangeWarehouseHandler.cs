using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.Warehouses.ChangeWarehouse;

public sealed class ChangeWarehouseHandler(IRequestContext context, InventoryDbContext db, ICommandValidation<ChangeWarehouse> validation)
    : CommandHandler<InventoryDbContext>(context, db)
{
    public async Task<WarehouseItem> Handle(ChangeWarehouse command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(InventoryPermissions.WarehousesManage, cancellationToken);
        await validation.EnsureValidAsync(command, cancellationToken);

        var warehouse = await Db.Warehouses.SingleOrDefaultAsync(w => w.Id == command.Id, cancellationToken) ?? throw WarehouseErrors.NotFound();
        if (!warehouse.IsActive)
        {
            throw StockErrors.WarehouseInactiveError();
        }

        if (command.Code is not null && command.Code != warehouse.Code)
        {
            throw WarehouseErrors.CodeImmutableError();
        }

        warehouse.Change(command.Name, command.Address, Clock.GetUtcNow());
        return WarehouseItem.From(warehouse, canManage: true);
    }
}
