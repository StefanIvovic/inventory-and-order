using BuildingBlocks.Validation;

namespace Inventory.Api.Features.Warehouses.CreateWarehouse;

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
