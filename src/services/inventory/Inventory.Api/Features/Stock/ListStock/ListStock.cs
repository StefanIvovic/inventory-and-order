using BuildingBlocks.Validation;
using FluentValidation;
using Inventory.Api.Persistence;

namespace Inventory.Api.Features.Stock.ListStock;

public sealed record ListStock(string? Q = null, Guid? WarehouseId = null, int Size = ListStock.DefaultSize, string? After = null, bool IncludeTotal = false)
{
    public const int DefaultSize = 25;
    public const int MaxSize = 100;
}

public sealed class ListStockValidator : CommandValidator<ListStock>
{
    public ListStockValidator()
    {
        RuleFor(x => x.Size).InclusiveBetween(1, ListStock.MaxSize);
        RuleFor(x => x.Q).MaximumLength(ProductCopy.NameMaxLength);
    }
}
