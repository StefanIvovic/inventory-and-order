using BuildingBlocks.Core.Errors;

namespace Order.Api.Ordering;

public sealed class NotEnoughStockException(long available)
    : DomainException(OrderErrors.NotEnoughStock, DomainErrorKind.Rule, $"Only {available} of this product are available.")
{
    public long Available { get; } = available;
}
