using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Order.Api.Authorization;

namespace Order.Tests;

public sealed class RoleAssignmentTests(ContainersFixture containers)
{
    private const string Tenant = "acme";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AssigningGrantsTheRoleOnTheTargetsNextRequestAndRepeatingChangesNothing()
    {
        await using var app = await MigratedAsync();
        var manager = await ManagerAsync(app);
        var clerk = await StaffAsync(app);
        Assert.Equal(HttpStatusCode.Forbidden, (await RolesAsync(app, clerk)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Put, manager, clerk, OrderRoles.Manager)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Put, manager, clerk, OrderRoles.Manager)).StatusCode);

        await Eventually.TrueAsync(async () => (await RolesAsync(app, clerk)).StatusCode == HttpStatusCode.OK, "the clerk can view roles");
        Assert.Equal([OrderRoles.Manager], await app.RolesOfAsync(Tenant, clerk));
    }

    [Fact]
    public async Task RemovingRevokesTheRoleOnTheTargetsNextRequestAndRemovingAgainChangesNothing()
    {
        await using var app = await MigratedAsync();
        var manager = await ManagerAsync(app);
        var clerk = await StaffAsync(app);
        await app.AssignAsync(Tenant, clerk, OrderRoles.Manager);
        Assert.Equal(HttpStatusCode.OK, (await RolesAsync(app, clerk)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Delete, manager, clerk, OrderRoles.Manager)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Delete, manager, clerk, OrderRoles.Manager)).StatusCode);

        await Eventually.TrueAsync(async () => (await RolesAsync(app, clerk)).StatusCode == HttpStatusCode.Forbidden, "the clerk can no longer view roles");
        Assert.Empty(await app.RolesOfAsync(Tenant, clerk));
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task WithoutTheAssignPermissionTheAnswerIs403BeforeAnythingElse(string method)
    {
        await using var app = await MigratedAsync();
        var viewer = await StaffAsync(app);
        await app.AssignAsync(Tenant, viewer, OrderRoles.Viewer);

        var response = await SendAsync(app, new HttpMethod(method), viewer, Guid.NewGuid(), "not-a-role");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(["order.roles.assign"], problem.GetProperty("missingPermissions").EnumerateArray().Select(p => p.GetString()));
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task AnUnknownRoleIsAValidationErrorBeforeTheUserIsLookedUp(string method)
    {
        await using var app = await MigratedAsync();
        var manager = await ManagerAsync(app);

        var response = await SendAsync(app, new HttpMethod(method), manager, Guid.NewGuid(), "identity.administrator");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("validation-failed", problem.GetProperty("code").GetString());
        Assert.Equal(["role"], problem.GetProperty("errors").EnumerateObject().Select(p => p.Name));
    }

    public static TheoryData<string, string> NotFoundTargets => new()
    {
        { "PUT", "unknown" },
        { "PUT", "other tenant" },
        { "PUT", "customer" },
        { "DELETE", "unknown" },
        { "DELETE", "other tenant" },
        { "DELETE", "customer" },
    };

    [Theory]
    [MemberData(nameof(NotFoundTargets))]
    public async Task AUserWhoIsNotStaffOfTheCallersTenantIsNotFound(string method, string target)
    {
        await using var app = await MigratedAsync();
        var manager = await ManagerAsync(app);
        var user = Guid.NewGuid();
        switch (target)
        {
            case "other tenant":
                await app.AddLocalUserAsync("globex", user);
                break;
            case "customer":
                await app.AddLocalUserAsync(Tenant, user, "customer");
                break;
        }

        var response = await SendAsync(app, new HttpMethod(method), manager, user, OrderRoles.Viewer);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await app.RolesOfAsync("globex", user));
    }

    [Fact]
    public async Task ADisabledUserCannotBeGivenARole()
    {
        await using var app = await MigratedAsync();
        var manager = await ManagerAsync(app);
        var clerk = Guid.NewGuid();
        await app.AddLocalUserAsync(Tenant, clerk, disabled: true);

        var response = await SendAsync(app, HttpMethod.Put, manager, clerk, OrderRoles.Viewer);

        await AssertConflictAsync(response, "user-disabled");
        Assert.Empty(await app.RolesOfAsync(Tenant, clerk));
    }

    [Fact]
    public async Task AManagerCannotRemoveTheirOwnManagerRole()
    {
        await using var app = await MigratedAsync();
        var manager = await ManagerAsync(app);

        var response = await SendAsync(app, HttpMethod.Delete, manager, manager, OrderRoles.Manager);

        await AssertConflictAsync(response, "cannot-remove-own-manager");
        Assert.Equal([OrderRoles.Manager], await app.RolesOfAsync(Tenant, manager));
    }

    [Fact]
    public async Task AManagerCanRemoveAnotherManagersManagerRole()
    {
        await using var app = await MigratedAsync();
        var manager = await ManagerAsync(app);
        var other = await ManagerAsync(app);

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Delete, manager, other, OrderRoles.Manager)).StatusCode);
        Assert.Empty(await app.RolesOfAsync(Tenant, other));
    }

    private static async Task AssertConflictAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(code, problem.GetProperty("code").GetString());
    }

    private static async Task<Guid> ManagerAsync(OrderApp app)
    {
        var manager = Guid.NewGuid();
        await app.AssignAsync(Tenant, manager, OrderRoles.Manager);
        return manager;
    }

    private static async Task<Guid> StaffAsync(OrderApp app)
    {
        var user = Guid.NewGuid();
        await app.AddLocalUserAsync(Tenant, user);
        return user;
    }

    private static async Task<HttpResponseMessage> SendAsync(OrderApp app, HttpMethod method, Guid caller, Guid target, string role)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(method, $"/users/{target}/roles/{role}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", OrderApp.StaffToken(caller, Tenant));
        return await client.SendAsync(request, Cancellation);
    }

    private static async Task<HttpResponseMessage> RolesAsync(OrderApp app, Guid user)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/roles");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", OrderApp.StaffToken(user, Tenant));
        return await client.SendAsync(request, Cancellation);
    }

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
