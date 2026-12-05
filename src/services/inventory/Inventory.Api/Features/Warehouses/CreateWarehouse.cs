using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;
using Wolverine;
using Wolverine.Http;

namespace Inventory.Api.Features.Warehouses;

public sealed record CreateWarehouse(string Code, string Name, string Address);

public sealed class CreateWarehouseValidator : CommandValidator<CreateWarehouse>
{
    public CreateWarehouseValidator()
    {
        WarehouseFieldRules.Code(RuleFor(x => x.Code));
        WarehouseFieldRules.Name(RuleFor(x => x.Name));
        WarehouseFieldRules.Address(RuleFor(x => x.Address));
    }
}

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

public static class CreateWarehouseEndpoint
{
    [WolverinePost("/warehouses")]
    public static async Task<IResult> Post(CreateWarehouse command, IMessageBus bus, CancellationToken cancellationToken)
    {
        var created = await bus.InvokeAsync<WarehouseItem>(command, cancellationToken);
        return Results.Created($"/warehouses/{created.Id}", created);
    }
}
