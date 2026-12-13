using Identity.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Api.Connect;

public sealed class RefreshClaims(IdentityDbContext db, TimeProvider clock)
{
    public static TimeSpan Lifetime { get; } = TimeSpan.FromHours(12);

    public async Task<bool> TryClaimAsync(Guid tokenId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var cutoff = now - Lifetime;
        await db.RefreshClaims.Where(c => c.ClaimedAt < cutoff).ExecuteDeleteAsync(cancellationToken);
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO refresh_claims (\"TokenId\", \"ClaimedAt\") VALUES ({tokenId}, {now}) ON CONFLICT DO NOTHING",
            cancellationToken);
        return inserted == 1;
    }
}
