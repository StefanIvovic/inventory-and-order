using Identity.Api.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using OpenIddict.Server;
using static OpenIddict.Server.OpenIddictServerEvents;
using static OpenIddict.Server.OpenIddictServerHandlers;

namespace Identity.Tests.Flow;

public enum RefreshPoint
{
    CheckedNotClaimed,
    ClaimedNotRedeemed,
    RedeemedNotAnswered,
}

public sealed class RefreshPausePoint(RefreshPoint point, string request, bool hold = true, bool reload = false)
{
    private const string Header = "X-Refresh-Request";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly HttpContextAccessor accessor = new();
    private readonly TaskCompletionSource<Guid> arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public static HttpClient Client(IdentityApp app, string name)
    {
        ArgumentNullException.ThrowIfNull(app);
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(Header, name);
        return client;
    }

    public static async Task<string?> TokenStatusAsync(IdentityApp app, Guid tokenId)
    {
        await using var scope = Scope(app);
        return await Tokens(scope).Where(t => t.Id == tokenId).Select(t => t.Status).SingleAsync(TestContext.Current.CancellationToken);
    }

    public static async Task<string?> AuthorizationStatusAsync(IdentityApp app, Guid tokenId)
    {
        await using var scope = Scope(app);
        return await Tokens(scope).Where(t => t.Id == tokenId).Select(t => t.Authorization!.Status).SingleAsync(TestContext.Current.CancellationToken);
    }

    public static async Task<bool> HasClaimAsync(IdentityApp app, Guid tokenId)
    {
        await using var scope = Scope(app);
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().RefreshClaims
            .AnyAsync(c => c.TokenId == tokenId, TestContext.Current.CancellationToken);
    }

    public Task<Guid> ArrivedAsync() => arrived.Task.WaitAsync(Patience, TestContext.Current.CancellationToken);

    public void Release() => released.TrySetResult();

    public void Register(IServiceCollection services)
    {
        services.AddSingleton<IHttpContextAccessor>(accessor);
        var server = services.AddOpenIddict().AddServer();
        if (point == RefreshPoint.CheckedNotClaimed)
        {
            server.AddEventHandler<ProcessAuthenticationContext>(handler => handler
                .UseInlineHandler(context => PauseAsync(context.Request, context.RefreshTokenPrincipal))
                .SetOrder(int.MaxValue)
                .SetType(OpenIddictServerHandlerType.Custom));
            return;
        }

        var order = point == RefreshPoint.ClaimedNotRedeemed ? RedeemTokenEntry.Descriptor.Order - 1 : RedeemTokenEntry.Descriptor.Order + 1;
        server.AddEventHandler<ProcessSignInContext>(handler => handler
            .UseInlineHandler(context => PauseAsync(
                context.Request,
                context.Transaction.GetProperty<ProcessAuthenticationContext>(typeof(ProcessAuthenticationContext).FullName!)?.RefreshTokenPrincipal))
            .SetOrder(order)
            .SetType(OpenIddictServerHandlerType.Custom));
    }

    private async ValueTask PauseAsync(OpenIddictRequest? oidcRequest, System.Security.Claims.ClaimsPrincipal? refreshToken)
    {
        var name = accessor.HttpContext?.Request.Headers[Header].ToString();
        if (oidcRequest?.IsRefreshTokenGrantType() != true
            || !string.Equals(name, request, StringComparison.Ordinal)
            || !Guid.TryParse(refreshToken?.GetTokenId(), out var tokenId))
        {
            return;
        }

        if (reload)
        {
            var db = accessor.HttpContext!.RequestServices.GetRequiredService<IdentityDbContext>();
            var entry = db.ChangeTracker.Entries<OpenIddictEntityFrameworkCoreToken<Guid>>().Single(candidate => candidate.Entity.Id == tokenId);
            await entry.ReloadAsync();
        }

        if (hold && arrived.TrySetResult(tokenId))
        {
            await released.Task.WaitAsync(Patience);
        }
    }

    private static AsyncServiceScope Scope(IdentityApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.Services.CreateAsyncScope();
    }

    private static IQueryable<OpenIddictEntityFrameworkCoreToken<Guid>> Tokens(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Set<OpenIddictEntityFrameworkCoreToken<Guid>>().AsNoTracking();
}
