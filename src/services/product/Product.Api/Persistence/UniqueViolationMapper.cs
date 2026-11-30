using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.AspNetCore.Errors;
using Npgsql;
using Product.Api.Catalog;

namespace Product.Api.Persistence;

public sealed class UniqueViolationMapper : IExceptionProblemMapper
{
    private static readonly Dictionary<string, (string Code, string Detail)> UniqueConstraints = new(StringComparer.Ordinal)
    {
        [ProductDbContext.ProductSkuIndex] = (ProductErrors.SkuTaken, ProductErrors.SkuTakenError().Message),
        [ProductDbContext.TenantCurrencyKey] = (CurrencyErrors.Exists, CurrencyErrors.ExistsError().Message),
    };

    public bool TryMap(Exception exception, HttpContext context, [NotNullWhen(true)] out MappedProblem? problem)
    {
        ArgumentNullException.ThrowIfNull(context);
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { ConstraintName: { } name } postgres && TryMap(postgres.SqlState, name, context, out var mapped))
            {
                problem = new MappedProblem(
                    StatusCodes.Status409Conflict,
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

    private static bool TryMap(string sqlState, string constraint, HttpContext context, out (string Code, string Detail) mapped)
    {
        if (sqlState == PostgresErrorCodes.UniqueViolation)
        {
            return UniqueConstraints.TryGetValue(constraint, out mapped);
        }

        if (sqlState is PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation)
        {
            var removing = HttpMethods.IsDelete(context.Request.Method);
            switch (constraint)
            {
                case ProductDbContext.ProductCurrencyForeignKey when removing:
                    mapped = (CurrencyErrors.InUse, CurrencyErrors.InUseError().Message);
                    return true;
                case ProductDbContext.ProductCurrencyForeignKey:
                    mapped = (CurrencyErrors.Unavailable, CurrencyErrors.UnavailableError().Message);
                    return true;
                case ProductDbContext.SettingsCurrencyForeignKey when removing:
                    mapped = (CurrencyErrors.IsDefault, CurrencyErrors.IsDefaultError().Message);
                    return true;
                case ProductDbContext.SettingsCurrencyForeignKey:
                    mapped = (CurrencyErrors.Unavailable, CurrencyErrors.UnavailableError().Message);
                    return true;
            }
        }

        mapped = default;
        return false;
    }
}
