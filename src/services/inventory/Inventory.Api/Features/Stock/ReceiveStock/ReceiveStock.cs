using BuildingBlocks.Validation;
using FluentValidation;

namespace Inventory.Api.Features.Stock.ReceiveStock;

public sealed record ReceiveStockBody(Guid ProductId, Guid WarehouseId, decimal Quantity);

public sealed record ReceiveStock(string? IdempotencyKey, Guid ProductId, Guid WarehouseId, decimal Quantity)
{
    public long WholeQuantity => (long)Quantity;
}

public sealed class ReceiveStockValidator : CommandValidator<ReceiveStock>
{
    public ReceiveStockValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Quantity)
            .Must(quantity => quantity > 0 && quantity <= long.MaxValue && decimal.Truncate(quantity) == quantity)
            .WithMessage("The quantity received must be a whole number above zero.");
    }
}
