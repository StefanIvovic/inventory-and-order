using BuildingBlocks.Core.Errors;

namespace Inventory.Api.Stock;

public static class WarehouseErrors
{
    public const string CodeTaken = "warehouse-code-taken";

    public const string CodeImmutable = "code-immutable";

    public const string HasStock = "warehouse-has-stock";

    public static NotFoundException NotFound() => new("warehouse");

    public static DomainException CodeTakenError() =>
        new(CodeTaken, DomainErrorKind.Conflict, "Another warehouse in this tenant already uses this code.");

    public static DomainException HasStockError() =>
        new(HasStock, DomainErrorKind.Rule, "A warehouse that holds stock cannot be deactivated.");

    public static DomainException CodeImmutableError() =>
        new(CodeImmutable, DomainErrorKind.Rule, "A warehouse's code cannot be changed.");
}
