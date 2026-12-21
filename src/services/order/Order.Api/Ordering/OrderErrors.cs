using BuildingBlocks.Core.Errors;

namespace Order.Api.Ordering;

public static class OrderErrors
{
    public const string NotEnoughStock = "not-enough-stock";

    public const string OrderNotCancellable = "order-not-cancellable";

    public static NotFoundException ProductNotFound() => new("product");
}
