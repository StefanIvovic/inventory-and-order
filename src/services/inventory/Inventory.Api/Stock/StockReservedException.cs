using BuildingBlocks.Core.Errors;

namespace Inventory.Api.Stock;

public sealed class StockReservedException(long reserved)
    : DomainException(StockErrors.StockReserved, DomainErrorKind.Rule, $"{reserved} of this product's units are reserved for orders, so on-hand cannot fall below {reserved}.")
{
    public long Reserved { get; } = reserved;
}
