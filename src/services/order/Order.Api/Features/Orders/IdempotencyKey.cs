using Order.Api.Ordering;

namespace Order.Api.Features.Orders;

public static class IdempotencyKey
{
    public const string Header = "Idempotency-Key";

    public static Guid Parse(string? value) =>
        Guid.TryParse(value, out var key) && key != Guid.Empty ? key : throw new IdempotencyKeyMissingException();
}
