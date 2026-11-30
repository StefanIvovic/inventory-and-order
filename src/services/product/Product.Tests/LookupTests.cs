using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Core.Identity;
using BuildingBlocks.Testing;

namespace Product.Tests;

public sealed class LookupTests(ContainersFixture containers)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static TheoryData<string> Callers => ["staff", "customer", "platform"];

    [Theory]
    [MemberData(nameof(Callers))]
    public async Task EverySignedInUserReadsTheProductStatuses(string caller)
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        var token = caller switch
        {
            "staff" => ProductApp.StaffToken(user, "acme"),
            "customer" => TestTokens.For(user, "acme", UserType.Customer, ProductApp.Audience),
            _ => TestTokens.Platform(user, ProductApp.Audience),
        };

        var response = await GetAsync(app, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(
            ["active|Active", "archived|Archived"],
            page.GetProperty("items").EnumerateArray().Select(i => $"{i.GetProperty("code").GetString()}|{i.GetProperty("name").GetString()}"));
    }

    [Fact]
    public async Task AnonymousCallerIs401()
    {
        await using var app = await MigratedAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(app, null)).StatusCode);
    }

    [Fact]
    public async Task StatusesAreSeededOnStartWithFixedIds()
    {
        await using var app = await MigratedAsync();
        await Eventually.TrueAsync(async () => await app.ScalarAsync<long>("SELECT count(*) FROM lookup_values") == 2, "both statuses are seeded");

        Assert.Equal(
            Product.Api.Catalog.ProductStatuses.ActiveValue.Id,
            await app.ScalarAsync<Guid>("SELECT \"Id\" FROM lookup_values WHERE \"Code\" = 'active'"));
    }

    private static async Task<HttpResponseMessage> GetAsync(ProductApp app, string? token)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/lookups/product-status/values");
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request, Cancellation);
    }

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
