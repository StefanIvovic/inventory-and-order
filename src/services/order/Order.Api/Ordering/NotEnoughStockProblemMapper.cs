using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.AspNetCore.Errors;

namespace Order.Api.Ordering;

public sealed class NotEnoughStockProblemMapper : IExceptionProblemMapper
{
    public bool TryMap(Exception exception, HttpContext context, [NotNullWhen(true)] out MappedProblem? problem)
    {
        if (exception is NotEnoughStockException shortage)
        {
            problem = new MappedProblem(
                StatusCodes.Status422UnprocessableEntity,
                OrderErrors.NotEnoughStock,
                shortage.Message,
                new Dictionary<string, object?>(StringComparer.Ordinal) { ["available"] = shortage.Available },
                LogLevel.Information);
            return true;
        }

        problem = null;
        return false;
    }
}
