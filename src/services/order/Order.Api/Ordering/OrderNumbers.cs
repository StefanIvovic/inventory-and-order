using Microsoft.EntityFrameworkCore;
using Npgsql;
using Order.Api.Persistence;

namespace Order.Api.Ordering;

public static class OrderNumbers
{
    public const long First = 1001;

    public const string NextSql =
        """
        INSERT INTO order_numbers ("TenantId", "Next") VALUES (@tenant, 1001)
        ON CONFLICT ("TenantId") DO UPDATE SET "Next" = order_numbers."Next" + 1
        RETURNING "Next" AS "Value"
        """;

    public static async Task<long> NextAsync(OrderDbContext db, string tenantId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var numbers = await db.Database
            .SqlQueryRaw<long>(NextSql, new NpgsqlParameter("tenant", tenantId))
            .ToListAsync(cancellationToken);
        return numbers.Single();
    }
}
