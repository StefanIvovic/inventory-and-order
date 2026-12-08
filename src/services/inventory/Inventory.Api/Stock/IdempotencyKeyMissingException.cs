namespace Inventory.Api.Stock;

public sealed class IdempotencyKeyMissingException : Exception
{
    public IdempotencyKeyMissingException()
        : base("The Idempotency-Key header is required and must be a UUID.")
    {
    }

    public IdempotencyKeyMissingException(string message)
        : base(message)
    {
    }

    public IdempotencyKeyMissingException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
