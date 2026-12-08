using BuildingBlocks.Validation;
using FluentValidation;
using Inventory.Api.Stock;

namespace Inventory.Api.Features.Stock.AdjustStock;

public sealed record AdjustStockBody(Guid ProductId, Guid WarehouseId, decimal Quantity, string? Reason);

public sealed record AdjustStock(string? IdempotencyKey, Guid ProductId, Guid WarehouseId, decimal Quantity, string? Reason)
{
    public long WholeQuantity => (long)Quantity;
}

public sealed class AdjustStockValidator : CommandValidator<AdjustStock>
{
    public AdjustStockValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Quantity)
            .Must(quantity => quantity != 0 && Math.Abs(quantity) <= long.MaxValue && decimal.Truncate(quantity) == quantity)
            .WithMessage("The adjustment must be a whole number other than zero.");
        RuleFor(x => x.Reason)
            .Must(reason => AdjustmentReasons.Find(reason) is not null)
            .WithMessage("The reason is required and must be one of the adjustment reasons.");
    }
}
