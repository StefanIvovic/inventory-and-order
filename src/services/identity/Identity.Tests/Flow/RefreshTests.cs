using System.Net;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Identity.Tests.Flow;

public sealed class RefreshTests(ContainersFixture containers)
{
    [Fact]
    public async Task RefreshRotatesAndOldTokenStopsWorking()
    {
        await using var app = await IdentityApp.StartAsync(containers);
        var first = await CodeFlow.SignInAsync(app);
        using var client = app.CreateClient();

        var second = await CodeFlow.RefreshAsync(client, first.RefreshToken!);
        var reused = await CodeFlow.RefreshAsync(client, first.RefreshToken!);

        Assert.Equal(HttpStatusCode.OK, second.Status);
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        Assert.NotEqual(first.AccessToken, second.AccessToken);
        Assert.Equal("invalid_grant", reused.Error);
    }

    [Fact]
    public async Task ReuseRevokesTheWholeChain()
    {
        await using var app = await IdentityApp.StartAsync(containers);
        var first = await CodeFlow.SignInAsync(app);
        using var client = app.CreateClient();
        var second = await CodeFlow.RefreshAsync(client, first.RefreshToken!);

        await CodeFlow.RefreshAsync(client, first.RefreshToken!);
        var afterReuse = await CodeFlow.RefreshAsync(client, second.RefreshToken!);

        Assert.Equal("invalid_grant", afterReuse.Error);
    }

    [Fact]
    public async Task SecurityStampChangeBlocksRefresh()
    {
        await using var app = await IdentityApp.StartAsync(containers);
        var tokens = await CodeFlow.SignInAsync(app);
        await app.WithUsersAsync(async users =>
            await users.UpdateSecurityStampAsync((await users.FindByNameAsync(IdentityApp.AdminEmail))!));
        using var client = app.CreateClient();

        var refreshed = await CodeFlow.RefreshAsync(client, tokens.RefreshToken!);

        Assert.Equal("invalid_grant", refreshed.Error);
    }

    [Fact]
    public async Task LockedOutUserCannotRefresh()
    {
        await using var app = await IdentityApp.StartAsync(containers);
        var tokens = await CodeFlow.SignInAsync(app);
        await app.WithUsersAsync(async users =>
            await users.SetLockoutEndDateAsync((await users.FindByNameAsync(IdentityApp.AdminEmail))!, DateTimeOffset.UtcNow.AddMinutes(10)));
        using var client = app.CreateClient();

        var refreshed = await CodeFlow.RefreshAsync(client, tokens.RefreshToken!);

        Assert.Equal("invalid_grant", refreshed.Error);
    }

    [Fact]
    public async Task SeveralRefreshesInARowEachRotate()
    {
        await using var app = await IdentityApp.StartAsync(containers);
        var current = await CodeFlow.SignInAsync(app);
        using var client = app.CreateClient();

        for (var i = 0; i < 3; i++)
        {
            var next = await CodeFlow.RefreshAsync(client, current.RefreshToken!);

            Assert.Equal(HttpStatusCode.OK, next.Status);
            Assert.NotEqual(current.RefreshToken, next.RefreshToken);
            current = next;
        }
    }

    [Fact]
    public async Task RefreshSucceedsWhenTheTokenIsReloadedBeforeRedemption()
    {
        var reload = new RefreshPausePoint(RefreshPoint.ClaimedNotRedeemed, "A", hold: false, reload: true);
        await using var app = await IdentityApp.StartAsync(containers, testServices: reload.Register);
        var tokens = await CodeFlow.SignInAsync(app);
        using var a = RefreshPausePoint.Client(app, "A");

        var refreshed = await CodeFlow.RefreshAsync(a, tokens.RefreshToken!);
        var next = await CodeFlow.RefreshAsync(a, refreshed.RefreshToken!);

        Assert.Equal(HttpStatusCode.OK, refreshed.Status);
        Assert.Equal(HttpStatusCode.OK, next.Status);
    }

    [Fact]
    public async Task DuplicateHeldAfterTheCheckLosesQuietly()
    {
        var pause = new RefreshPausePoint(RefreshPoint.CheckedNotClaimed, "B");
        await using var app = await IdentityApp.StartAsync(containers, testServices: pause.Register);
        var tokens = await CodeFlow.SignInAsync(app);
        using var a = RefreshPausePoint.Client(app, "A");
        using var b = RefreshPausePoint.Client(app, "B");

        var held = CodeFlow.RefreshAsync(b, tokens.RefreshToken!);
        var tokenId = await pause.ArrivedAsync();
        Assert.Equal(Statuses.Valid, await RefreshPausePoint.TokenStatusAsync(app, tokenId));
        Assert.False(await RefreshPausePoint.HasClaimAsync(app, tokenId));
        var winner = await CodeFlow.RefreshAsync(a, tokens.RefreshToken!);
        pause.Release();
        var loser = await held;
        var next = await CodeFlow.RefreshAsync(a, winner.RefreshToken!);

        Assert.Equal(HttpStatusCode.OK, winner.Status);
        Assert.Equal("invalid_grant", loser.Error);
        Assert.Equal(Statuses.Valid, await RefreshPausePoint.AuthorizationStatusAsync(app, tokenId));
        Assert.Equal(HttpStatusCode.OK, next.Status);
    }

    [Fact]
    public async Task DuplicateBetweenClaimAndRedemptionIsRejectedAndTheWinnerSucceeds()
    {
        var pause = new RefreshPausePoint(RefreshPoint.ClaimedNotRedeemed, "A");
        await using var app = await IdentityApp.StartAsync(containers, testServices: pause.Register);
        var tokens = await CodeFlow.SignInAsync(app);
        using var a = RefreshPausePoint.Client(app, "A");
        using var c = RefreshPausePoint.Client(app, "C");

        var held = CodeFlow.RefreshAsync(a, tokens.RefreshToken!);
        var tokenId = await pause.ArrivedAsync();
        Assert.Equal(Statuses.Valid, await RefreshPausePoint.TokenStatusAsync(app, tokenId));
        Assert.True(await RefreshPausePoint.HasClaimAsync(app, tokenId));
        var duplicate = await CodeFlow.RefreshAsync(c, tokens.RefreshToken!);
        var authorizationAfterDuplicate = await RefreshPausePoint.AuthorizationStatusAsync(app, tokenId);
        pause.Release();
        var winner = await held;
        var next = await CodeFlow.RefreshAsync(a, winner.RefreshToken!);

        Assert.Equal("invalid_grant", duplicate.Error);
        Assert.Equal(Statuses.Valid, authorizationAfterDuplicate);
        Assert.Equal(HttpStatusCode.OK, winner.Status);
        Assert.Equal(HttpStatusCode.OK, next.Status);
    }

    [Fact]
    public async Task DuplicateAfterRedemptionRevokesTheSignIn()
    {
        var pause = new RefreshPausePoint(RefreshPoint.RedeemedNotAnswered, "A");
        await using var app = await IdentityApp.StartAsync(containers, testServices: pause.Register);
        var tokens = await CodeFlow.SignInAsync(app);
        using var a = RefreshPausePoint.Client(app, "A");
        using var c = RefreshPausePoint.Client(app, "C");

        var held = CodeFlow.RefreshAsync(a, tokens.RefreshToken!);
        var tokenId = await pause.ArrivedAsync();
        Assert.Equal(Statuses.Redeemed, await RefreshPausePoint.TokenStatusAsync(app, tokenId));
        var duplicate = await CodeFlow.RefreshAsync(c, tokens.RefreshToken!);
        var authorizationAfterDuplicate = await RefreshPausePoint.AuthorizationStatusAsync(app, tokenId);
        pause.Release();
        var winner = await held;

        Assert.Equal("invalid_grant", duplicate.Error);
        Assert.Equal(Statuses.Revoked, authorizationAfterDuplicate);
        if (winner.Status == HttpStatusCode.OK)
        {
            Assert.Equal("invalid_grant", (await CodeFlow.RefreshAsync(a, winner.RefreshToken!)).Error);
        }
        else
        {
            Assert.Equal("invalid_grant", winner.Error);
        }
    }

    [Fact]
    public async Task ConcurrentRefreshSucceedsExactlyOnce()
    {
        await using var app = await IdentityApp.StartAsync(containers);
        var tokens = await CodeFlow.SignInAsync(app);
        using var client = app.CreateClient();

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => CodeFlow.RefreshAsync(client, tokens.RefreshToken!)));

        Assert.Single(results, r => r.Status == HttpStatusCode.OK);
        Assert.All(results.Where(r => r.Status != HttpStatusCode.OK), r => Assert.Equal("invalid_grant", r.Error));
    }
}
