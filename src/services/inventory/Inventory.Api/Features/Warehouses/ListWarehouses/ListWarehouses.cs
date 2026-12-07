using BuildingBlocks.Validation;
using FluentValidation;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;

namespace Inventory.Api.Features.Warehouses.ListWarehouses;

public sealed record ListWarehouses(string? Q = null, string Status = ListWarehouses.DefaultStatus, int Size = ListWarehouses.DefaultSize, string? After = null, bool IncludeTotal = false)
{
    public const int DefaultSize = 25;
    public const int MaxSize = 100;
    public const string DefaultStatus = WarehouseStatuses.Active;
    public const string AllStatuses = "all";
}

public sealed class ListWarehousesValidator : CommandValidator<ListWarehouses>
{
    public ListWarehousesValidator()
    {
        RuleFor(x => x.Size).InclusiveBetween(1, ListWarehouses.MaxSize);
        RuleFor(x => x.Q).MaximumLength(Warehouse.NameMaxLength);
        RuleFor(x => x.Status).Must(s => s is WarehouseStatuses.Active or WarehouseStatuses.Inactive or ListWarehouses.AllStatuses)
            .WithMessage("The status is active, inactive or all.");
    }
}
