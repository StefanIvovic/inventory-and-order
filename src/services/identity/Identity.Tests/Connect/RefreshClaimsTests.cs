using Identity.Api.Connect;
using Identity.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.Tests.Connect;

public sealed class RefreshClaimsTests(ContainersFixture containers)
{
    [Fact]
    public async Task TheFirstClaimWinsAndALaterOneLoses()
    {
        await using var app = await StartAsync();
        var token = Guid.NewGuid();

        var first = await ClaimAsync(app, token);
        var second = await ClaimAsync(app, token);

        Assert.True(first);
        Assert.False(second);
    }

    [Fact]
    public async Task ParallelClaimsForOneTokenHaveExactlyOneWinner()
    {
        await using var app = await StartAsync();
        var token = Guid.NewGuid();

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => ClaimAsync(app, token))));

        Assert.Single(results, won => won);
    }

    [Fact]
    public async Task AnotherTokenClaimsOnItsOwn()
    {
        await using var app = await StartAsync();
        await ClaimAsync(app, Guid.NewGuid());

        var other = await ClaimAsync(app, Guid.NewGuid());

        Assert.True(other);
    }

    [Fact]
    public async Task TheNextClaimRemovesClaimsOlderThanTheLifetime()
    {
        await using var app = await StartAsync();
        var now = DateTimeOffset.UtcNow;
        var expired = Guid.NewGuid();
        var recent = Guid.NewGuid();
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            db.RefreshClaims.Add(RefreshClaim.Create(expired, now - RefreshClaims.Lifetime - TimeSpan.FromMinutes(1)));
            db.RefreshClaims.Add(RefreshClaim.Create(recent, now - RefreshClaims.Lifetime + TimeSpan.FromMinutes(5)));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await ClaimAsync(app, Guid.NewGuid());

        await using var check = app.Services.CreateAsyncScope();
        var remaining = await check.ServiceProvider.GetRequiredService<IdentityDbContext>().RefreshClaims
            .Select(c => c.TokenId)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(expired, remaining);
        Assert.Contains(recent, remaining);
        Assert.Equal(2, remaining.Count);
    }

    private async Task<IdentityApp> StartAsync()
    {
        var app = await IdentityApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }

    private static async Task<bool> ClaimAsync(IdentityApp app, Guid token)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<RefreshClaims>().TryClaimAsync(token, TestContext.Current.CancellationToken);
    }
}
