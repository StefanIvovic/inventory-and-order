using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.AspNetCore.Errors;

namespace Inventory.Api.Stock;

public sealed class StockReservedProblemMapper : IExceptionProblemMapper
{
    public bool TryMap(Exception exception, HttpContext context, [NotNullWhen(true)] out MappedProblem? problem)
    {
        if (exception is StockReservedException reserved)
        {
            problem = new MappedProblem(
                StatusCodes.Status422UnprocessableEntity,
                StockErrors.StockReserved,
                reserved.Message,
                new Dictionary<string, object?>(StringComparer.Ordinal) { ["reserved"] = reserved.Reserved },
                LogLevel.Information);
            return true;
        }

        problem = null;
        return false;
    }
}
