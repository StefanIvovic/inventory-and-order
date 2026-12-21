using BuildingBlocks.Core.Errors;

namespace Order.Api.Ordering;

public static class OrderErrors
{
    public const string NotEnoughStock = "not-enough-stock";

    public const string OrderNotCancellable = "order-not-cancellable";

    public const string CartEmpty = "cart-empty";

    public const string CartNotOrderable = "cart-not-orderable";

    public const string IdempotencyKeyMissing = "idempotency-key-missing";

    public const string IdempotencyKeyReused = "idempotency-key-reused";

    public static NotFoundException ProductNotFound() => new("product");

    public static DomainException CartEmptyError() =>
        new(CartEmpty, DomainErrorKind.Rule, "The cart is empty.");

    public static DomainException CartNotOrderableError() =>
        new(CartNotOrderable, DomainErrorKind.Rule, "Some lines in the cart can't be ordered right now. The cart shows which.");

    public static DomainException IdempotencyKeyReusedError() =>
        new(IdempotencyKeyReused, DomainErrorKind.Rule, "This Idempotency-Key was already used for another order.");
}
