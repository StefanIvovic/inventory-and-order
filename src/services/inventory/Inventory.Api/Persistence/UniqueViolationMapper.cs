using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.AspNetCore.Errors;
using Inventory.Api.Stock;
using Npgsql;

namespace Inventory.Api.Persistence;

public sealed class UniqueViolationMapper : IExceptionProblemMapper
{
    private static readonly Dictionary<string, (int Status, string Code, string Detail)> UniqueConstraints = new(StringComparer.Ordinal)
    {
        [InventoryDbContext.WarehouseCodeIndex] = (StatusCodes.Status409Conflict, WarehouseErrors.CodeTaken, WarehouseErrors.CodeTakenError().Message),
        [InventoryDbContext.StockEntryKeyIndex] = (StatusCodes.Status422UnprocessableEntity, StockErrors.IdempotencyKeyReused, StockErrors.IdempotencyKeyReusedError().Message),
    };

    public bool TryMap(Exception exception, HttpContext context, [NotNullWhen(true)] out MappedProblem? problem)
    {
        ArgumentNullException.ThrowIfNull(context);
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: { } name }
                && UniqueConstraints.TryGetValue(name, out var mapped))
            {
                problem = new MappedProblem(
                    mapped.Status,
                    mapped.Code,
                    mapped.Detail,
                    new Dictionary<string, object?>(StringComparer.Ordinal),
                    LogLevel.Information);
                return true;
            }
        }

        problem = null;
        return false;
    }
}
