using BuildingBlocks.Core.Errors;

namespace Inventory.Api.Stock;

public static class StockErrors
{
    public const string ProductArchived = "product-archived";

    public const string WarehouseInactive = "warehouse-inactive";

    public const string IdempotencyKeyMissing = "idempotency-key-missing";

    public const string IdempotencyKeyReused = "idempotency-key-reused";

    public static NotFoundException ProductNotFound() => new("product");

    public static DomainException ProductArchivedError() =>
        new(ProductArchived, DomainErrorKind.Conflict, "Stock cannot be received for an archived product.");

    public static DomainException WarehouseInactiveError() =>
        new(WarehouseInactive, DomainErrorKind.Conflict, "The warehouse is inactive.");

    public static DomainException IdempotencyKeyReusedError() =>
        new(IdempotencyKeyReused, DomainErrorKind.Rule, "This Idempotency-Key was already used for a different change.");
}
