using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Testing;
using Identity.Contracts;
using Inventory.Api.Authorization;

namespace Inventory.Tests;

public sealed class RolesTests(ContainersFixture containers)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WithoutThePermissionTheAnswerIs403ListingIt()
    {
        await using var app = await MigratedAsync();

        var response = await GetAsync(app, InventoryApp.StaffToken(Guid.NewGuid(), "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(["inventory.roles.view"], problem.GetProperty("missingPermissions").EnumerateArray().Select(p => p.GetString()));
    }

    [Fact]
    public async Task TheManagerGetsTheCatalogueAndMayAssign()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("acme", user, InventoryRoles.Manager);

        var response = await GetAsync(app, InventoryApp.StaffToken(user, "acme"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        var roles = body.GetProperty("roles").EnumerateArray().ToList();
        Assert.Equal(["inventory.manager", "inventory.operator", "inventory.viewer"], roles.Select(r => r.GetProperty("name").GetString()));
        Assert.Equal(["Manager", "Operator", "Viewer"], roles.Select(r => r.GetProperty("displayName").GetString()));
        var permissions = roles.ToDictionary(
            r => r.GetProperty("name").GetString()!,
            r => r.GetProperty("permissions").EnumerateArray().Select(p => (p.GetProperty("name").GetString(), p.GetProperty("displayName").GetString())).ToList());
        Assert.Equal(
            [
                ("inventory.roles.assign", "Assign Inventory roles"),
                ("inventory.warehouses.manage", "Manage warehouses"),
                ("inventory.stock.manage", "Receive and adjust stock"),
                ("inventory.roles.view", "View Inventory roles"),
                ("inventory.stock.view", "View stock"),
                ("inventory.warehouses.view", "View warehouses"),
            ],
            permissions["inventory.manager"]);
        Assert.Equal(
            [("inventory.stock.manage", "Receive and adjust stock"), ("inventory.stock.view", "View stock"), ("inventory.warehouses.view", "View warehouses")],
            permissions["inventory.operator"]);
        Assert.Equal([("inventory.stock.view", "View stock"), ("inventory.warehouses.view", "View warehouses")], permissions["inventory.viewer"]);
        Assert.True(body.GetProperty("canAssign").GetBoolean());
    }

    [Theory]
    [InlineData(InventoryRoles.Viewer)]
    [InlineData(InventoryRoles.Operator)]
    public async Task ViewerAndOperatorDoNotSeeRoles(string role)
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("acme", user, role);

        var response = await GetAsync(app, InventoryApp.StaffToken(user, "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AnAssignmentInAnotherTenantGrantsNothing()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("globex", user, InventoryRoles.Manager);

        var response = await GetAsync(app, InventoryApp.StaffToken(user, "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CustomersGetNoInventoryPermissions()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("acme", user, InventoryRoles.Manager);

        var response = await GetAsync(app, InventoryApp.CustomerToken(user, "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ThePlatformAdminGetsNoInventoryPermissions()
    {
        await using var app = await MigratedAsync();

        var response = await GetAsync(app, TestTokens.Platform(Guid.NewGuid(), InventoryApp.Audience));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AnAssignmentForAUserNotKnownAsStaffGrantsNothing()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AddLocalUserAsync("acme", user, userType: null);
        await app.AssignWithoutLocalUserAsync("acme", user, InventoryRoles.Manager);

        var response = await GetAsync(app, InventoryApp.StaffToken(user, "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ADisabledLocalUserGetsNoPermissions()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AddLocalUserAsync("acme", user, disabled: true);
        await app.AssignWithoutLocalUserAsync("acme", user, InventoryRoles.Manager);

        var response = await GetAsync(app, InventoryApp.StaffToken(user, "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DisablingAnAllowedUserTakesEffectOnTheNextRequest()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("acme", user, InventoryRoles.Manager);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(app, InventoryApp.StaffToken(user, "acme"))).StatusCode);

        await app.InvokeAsync("acme", new UserDisabled(user, "acme"));

        await Eventually.TrueAsync(
            async () => (await GetAsync(app, InventoryApp.StaffToken(user, "acme"))).StatusCode == HttpStatusCode.Forbidden,
            "the disabled user's cached permissions are refreshed");
    }

    [Fact]
    public async Task ACustomerLocalUserGetsNoPermissionsEvenWithAStaffToken()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AddLocalUserAsync("acme", user, "customer");
        await app.AssignWithoutLocalUserAsync("acme", user, InventoryRoles.Manager);

        var response = await GetAsync(app, InventoryApp.StaffToken(user, "acme"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public void EveryRoleAndPermissionHasADisplayName()
    {
        Assert.Equal(InventoryRoles.Tenant.Keys.Order(StringComparer.Ordinal), InventoryRoles.DisplayNames.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(InventoryPermissions.All.Order(StringComparer.Ordinal), InventoryPermissions.DisplayNames.Keys.Order(StringComparer.Ordinal));
        Assert.All(InventoryRoles.Tenant.Values.SelectMany(p => p), permission => Assert.Contains(permission, InventoryPermissions.All));
    }

    [Fact]
    public void TheManagerHoldsEveryPermissionAndEachLowerRoleASubset()
    {
        var manager = InventoryRoles.Tenant[InventoryRoles.Manager].ToHashSet();
        var @operator = InventoryRoles.Tenant[InventoryRoles.Operator].ToHashSet();
        var viewer = InventoryRoles.Tenant[InventoryRoles.Viewer].ToHashSet();

        Assert.Equal(InventoryPermissions.All.Order(StringComparer.Ordinal), manager.Order(StringComparer.Ordinal));
        Assert.Subset(manager, @operator);
        Assert.Subset(@operator, viewer);
    }

    private static async Task<HttpResponseMessage> GetAsync(InventoryApp app, string token)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/roles");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request, Cancellation);
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
