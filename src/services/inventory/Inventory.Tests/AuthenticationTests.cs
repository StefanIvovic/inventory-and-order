using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Core.Identity;
using BuildingBlocks.Testing;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Inventory.Tests;

public sealed class AuthenticationTests(ContainersFixture containers)
{
    private const string AnyPath = "/no-such-route";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static Dictionary<string, object> Staff(string audience = InventoryApp.Audience) => new()
    {
        [AppClaimTypes.Subject] = Guid.NewGuid().ToString(),
        [AppClaimTypes.TenantId] = "acme",
        [AppClaimTypes.UserType] = "staff",
        [JwtRegisteredClaimNames.Aud] = audience,
    };

    public static TheoryData<string, string?> Unauthenticated => new()
    {
        { "no token", null },
        { "expired", TestTokens.Raw(Staff(), DateTimeOffset.UtcNow.AddMinutes(-5)) },
        { "another audience", TestTokens.Raw(Staff("product")) },
        { "unknown signing key", TestTokens.Raw(Staff(), signWithUnknownKey: true) },
    };

    [Theory]
    [MemberData(nameof(Unauthenticated))]
    public async Task InvalidTokensAre401(string reason, string? token)
    {
        await using var app = await MigratedAsync();

        var response = await GetAsync(app, token);

        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, reason);
    }

    [Fact]
    public async Task AValidStaffTokenPassesAuthentication()
    {
        await using var app = await MigratedAsync();

        var response = await GetAsync(app, TestTokens.For(Guid.NewGuid(), "acme", audience: InventoryApp.Audience));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ATokenMalformedAsAnIdentityIs401InvalidIdentity()
    {
        await using var app = await MigratedAsync();
        var claims = Staff();
        claims.Remove(AppClaimTypes.TenantId);

        var response = await GetAsync(app, TestTokens.Raw(claims));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("invalid-identity", problem.GetProperty("code").GetString());
    }

    private static async Task<HttpResponseMessage> GetAsync(InventoryApp app, string? token)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, AnyPath);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request, Cancellation);
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
