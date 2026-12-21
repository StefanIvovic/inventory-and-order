using BuildingBlocks.Core.Errors;

namespace Order.Api.Ordering;

public static class OrderErrors
{
    public const string NotEnoughStock = "not-enough-stock";

    public static NotFoundException ProductNotFound() => new("product");
}
