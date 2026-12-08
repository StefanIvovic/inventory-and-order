using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.AspNetCore.Errors;

namespace Inventory.Api.Stock;

public sealed class IdempotencyKeyProblemMapper : IExceptionProblemMapper
{
    public bool TryMap(Exception exception, HttpContext context, [NotNullWhen(true)] out MappedProblem? problem)
    {
        if (exception is IdempotencyKeyMissingException missing)
        {
            problem = new MappedProblem(
                StatusCodes.Status400BadRequest,
                StockErrors.IdempotencyKeyMissing,
                missing.Message,
                new Dictionary<string, object?>(StringComparer.Ordinal),
                LogLevel.Information);
            return true;
        }

        problem = null;
        return false;
    }
}
