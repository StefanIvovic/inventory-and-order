using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Identity.Contracts;

namespace Inventory.Tests;

public sealed class FirstAdminTests(ContainersFixture containers)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TenantCreatedAloneLetsTheFirstAdminInWithAssignRights()
    {
        await using var app = await MigratedAsync();
        var admin = Guid.NewGuid();

        await app.InvokeAsync("acme", new TenantCreated("acme", admin));

        var response = await GetRolesAsync(app, admin);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.True(body.GetProperty("canAssign").GetBoolean());
    }

    [Fact]
    public async Task ADisabledFirstAdminLosesAccess()
    {
        await using var app = await MigratedAsync();
        var admin = Guid.NewGuid();
        await app.InvokeAsync("acme", new TenantCreated("acme", admin));
        Assert.Equal(HttpStatusCode.OK, (await GetRolesAsync(app, admin)).StatusCode);

        await app.InvokeAsync("acme", new UserDisabled(admin, "acme"));

        await Eventually.TrueAsync(async () => (await GetRolesAsync(app, admin)).StatusCode == HttpStatusCode.Forbidden, "the disabled admin is refused");
    }

    private static async Task<HttpResponseMessage> GetRolesAsync(InventoryApp app, Guid user)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/roles");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", InventoryApp.StaffToken(user, "acme"));
        return await client.SendAsync(request, Cancellation);
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
