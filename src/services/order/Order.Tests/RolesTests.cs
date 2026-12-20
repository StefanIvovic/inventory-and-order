using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Testing;
using Identity.Contracts;
using Order.Api.Authorization;

namespace Order.Tests;

public sealed class RolesTests(ContainersFixture containers)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WithoutThePermissionTheAnswerIs403ListingIt()
    {
        await using var app = await MigratedAsync();

        var response = await GetAsync(app, OrderApp.StaffToken(Guid.NewGuid(), "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(["order.roles.view"], problem.GetProperty("missingPermissions").EnumerateArray().Select(p => p.GetString()));
    }

    [Fact]
    public async Task TheManagerGetsTheCatalogueAndMayAssign()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("acme", user, OrderRoles.Manager);

        var response = await GetAsync(app, OrderApp.StaffToken(user, "acme"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        var roles = body.GetProperty("roles").EnumerateArray().ToList();
        Assert.Equal(["order.manager", "order.viewer"], roles.Select(r => r.GetProperty("name").GetString()));
        Assert.Equal(["Manager", "Viewer"], roles.Select(r => r.GetProperty("displayName").GetString()));
        var permissions = roles.ToDictionary(
            r => r.GetProperty("name").GetString()!,
            r => r.GetProperty("permissions").EnumerateArray().Select(p => (p.GetProperty("name").GetString(), p.GetProperty("displayName").GetString())).ToList());
        Assert.Equal(
            [
                ("order.roles.assign", "Assign Order roles"),
                ("order.orders.cancel", "Cancel orders"),
                ("order.roles.view", "View Order roles"),
                ("order.orders.view", "View orders"),
            ],
            permissions["order.manager"]);
        Assert.Equal([("order.orders.view", "View orders")], permissions["order.viewer"]);
        Assert.True(body.GetProperty("canAssign").GetBoolean());
    }

    [Theory]
    [InlineData(OrderRoles.Viewer)]
    public async Task TheViewerDoesNotSeeRoles(string role)
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("acme", user, role);

        var response = await GetAsync(app, OrderApp.StaffToken(user, "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AnAssignmentInAnotherTenantGrantsNothing()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("globex", user, OrderRoles.Manager);

        var response = await GetAsync(app, OrderApp.StaffToken(user, "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ACustomerDoesNotSeeRoles()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("acme", user, OrderRoles.Manager);

        var response = await GetAsync(app, OrderApp.CustomerToken(user, "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ThePlatformAdminGetsNoOrderPermissions()
    {
        await using var app = await MigratedAsync();

        var response = await GetAsync(app, TestTokens.Platform(Guid.NewGuid(), OrderApp.Audience));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AnAssignmentForAUserNotKnownAsStaffGrantsNothing()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AddLocalUserAsync("acme", user, userType: null);
        await app.AssignWithoutLocalUserAsync("acme", user, OrderRoles.Manager);

        var response = await GetAsync(app, OrderApp.StaffToken(user, "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ADisabledLocalUserGetsNoPermissions()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AddLocalUserAsync("acme", user, disabled: true);
        await app.AssignWithoutLocalUserAsync("acme", user, OrderRoles.Manager);

        var response = await GetAsync(app, OrderApp.StaffToken(user, "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DisablingAnAllowedUserTakesEffectOnTheNextRequest()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("acme", user, OrderRoles.Manager);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(app, OrderApp.StaffToken(user, "acme"))).StatusCode);

        await app.InvokeAsync("acme", new UserDisabled(user, "acme"));

        await Eventually.TrueAsync(
            async () => (await GetAsync(app, OrderApp.StaffToken(user, "acme"))).StatusCode == HttpStatusCode.Forbidden,
            "the disabled user's cached permissions are refreshed");
    }

    [Fact]
    public async Task ACustomerLocalUserGetsNoPermissionsEvenWithAStaffToken()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AddLocalUserAsync("acme", user, "customer");
        await app.AssignWithoutLocalUserAsync("acme", user, OrderRoles.Manager);

        var response = await GetAsync(app, OrderApp.StaffToken(user, "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public void EveryRoleAndStaffPermissionHasADisplayName()
    {
        Assert.Equal(OrderRoles.Tenant.Keys.Order(StringComparer.Ordinal), OrderRoles.DisplayNames.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(OrderPermissions.Staff.Order(StringComparer.Ordinal), OrderPermissions.DisplayNames.Keys.Order(StringComparer.Ordinal));
        Assert.All(OrderRoles.Tenant.Values.SelectMany(p => p), permission => Assert.Contains(permission, OrderPermissions.Staff));
    }

    [Fact]
    public void TheManagerHoldsEveryStaffPermissionAndTheViewerASubset()
    {
        var manager = OrderRoles.Tenant[OrderRoles.Manager].ToHashSet();
        var viewer = OrderRoles.Tenant[OrderRoles.Viewer].ToHashSet();

        Assert.Equal(OrderPermissions.Staff.Order(StringComparer.Ordinal), manager.Order(StringComparer.Ordinal));
        Assert.Subset(manager, viewer);
    }

    [Fact]
    public void NoRoleHoldsACustomerPermission()
    {
        Assert.Empty(OrderRoles.Tenant.Values.SelectMany(p => p).Intersect(OrderPermissions.Customer));
    }

    private static async Task<HttpResponseMessage> GetAsync(OrderApp app, string token)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/roles");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request, Cancellation);
    }

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
