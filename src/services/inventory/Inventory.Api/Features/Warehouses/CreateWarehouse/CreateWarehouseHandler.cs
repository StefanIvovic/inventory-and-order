using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.Warehouses.CreateWarehouse;

public sealed class CreateWarehouseHandler(IRequestContext context, InventoryDbContext db, ICommandValidation<CreateWarehouse> validation)
    : CommandHandler<InventoryDbContext>(context, db)
{
    public async Task<WarehouseItem> Handle(CreateWarehouse command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(InventoryPermissions.WarehousesManage, cancellationToken);
        await validation.EnsureValidAsync(command, cancellationToken);

        var normalized = Warehouse.Normalize(command.Code);
        if (await Db.Warehouses.AnyAsync(w => w.NormalizedCode == normalized, cancellationToken))
        {
            throw WarehouseErrors.CodeTakenError();
        }

        var warehouse = Warehouse.Create(command.Code, command.Name, command.Address, Clock.GetUtcNow());
        Db.Warehouses.Add(warehouse);
        return WarehouseItem.From(warehouse, canManage: true);
    }
}
