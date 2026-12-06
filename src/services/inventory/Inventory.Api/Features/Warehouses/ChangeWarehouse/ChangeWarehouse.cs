using BuildingBlocks.Validation;

namespace Inventory.Api.Features.Warehouses.ChangeWarehouse;

public sealed record ChangeWarehouseBody(string Name, string Address, string? Code);

public sealed record ChangeWarehouse(Guid Id, string Name, string Address, string? Code);

public sealed class ChangeWarehouseValidator : CommandValidator<ChangeWarehouse>
{
    public ChangeWarehouseValidator()
    {
        WarehouseFieldRules.Name(RuleFor(x => x.Name));
        WarehouseFieldRules.Address(RuleFor(x => x.Address));
    }
}
