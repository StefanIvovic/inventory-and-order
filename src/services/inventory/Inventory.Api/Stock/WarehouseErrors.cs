using BuildingBlocks.Core.Errors;

namespace Inventory.Api.Stock;

public static class WarehouseErrors
{
    public const string CodeTaken = "warehouse-code-taken";

    public static DomainException CodeTakenError() =>
        new(CodeTaken, DomainErrorKind.Conflict, "Another warehouse in this tenant already uses this code.");
}
