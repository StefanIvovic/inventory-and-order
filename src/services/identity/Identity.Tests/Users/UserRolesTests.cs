using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Identity.Api.Authorization;
using Identity.Api.Users;
using static Identity.Tests.Users.StaffRoleListTests;

namespace Identity.Tests.Users;

public sealed class UserRolesTests(ContainersFixture containers)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnswersThePersonsEmailAndRoles()
    {
        await using var app = await IdentityApp.StartAsync(containers);
        var tenant = await app.CreateTenantAsync("acme");
        var bea = await UserSetup.CreateStaffAsync(app, tenant, "bea@acme.test", IdentityRoles.Viewer);
        using var client = app.CreateClient();
        var admin = IdentityApp.StaffToken(tenant.AdminUserId, tenant.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsync($"/users/{bea}/roles/{IdentityRoles.Administrator}", admin)).StatusCode);

        var person = await RolesAsync(client, admin, bea);

        Assert.Equal(bea, person.GetProperty("id").GetGuid());
        Assert.Equal("bea@acme.test", person.GetProperty("email").GetString());
        Assert.Equal([IdentityRoles.Administrator, IdentityRoles.Viewer], Roles(person));
        Assert.True(person.GetProperty("actions").GetProperty("canAssignRoles").GetBoolean());
    }

    [Fact]
    public async Task ADisabledPersonIsShownButTheirRolesCannotBeAssigned()
    {
        await using var app = await IdentityApp.StartAsync(containers);
        var tenant = await app.CreateTenantAsync("acme");
        var gone = await UserSetup.CreateStaffAsync(app, tenant, "gone@acme.test", IdentityRoles.Viewer);
        using var client = app.CreateClient();
        var admin = IdentityApp.StaffToken(tenant.AdminUserId, tenant.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/users/{gone}/disable", null, admin)).StatusCode);

        var person = await RolesAsync(client, admin, gone);

        Assert.Equal([IdentityRoles.Viewer], Roles(person));
        Assert.False(person.GetProperty("actions").GetProperty("canAssignRoles").GetBoolean());
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("customer")]
    [InlineData("other-tenant")]
    public async Task AnyoneButTheTenantsStaffIsNotFound(string target)
    {
        await using var app = await IdentityApp.StartAsync(containers);
        var tenant = await app.CreateTenantAsync("acme");
        using var client = app.CreateClient();
        var id = target switch
        {
            "customer" => (await app.CreateUserAsync("shopper@mail.test", "Shopper#Pass1", tenant.Id, UserTypes.Customer)).Id,
            "other-tenant" => (await app.CreateTenantAsync("globex")).AdminUserId,
            _ => Guid.NewGuid(),
        };

        var response = await client.GetAsync($"/users/{id}/roles", IdentityApp.StaffToken(tenant.AdminUserId, tenant.Id));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(IdentityRoles.Viewer)]
    [InlineData(null)]
    public async Task OnlyThoseWhoMayAssignRolesMayRead(string? role)
    {
        await using var app = await IdentityApp.StartAsync(containers);
        var tenant = await app.CreateTenantAsync("acme");
        var caller = await UserSetup.CreateStaffAsync(app, tenant, "caller@acme.test", role);
        using var client = app.CreateClient();

        var response = await client.GetAsync($"/users/{tenant.AdminUserId}/roles", IdentityApp.StaffToken(caller, tenant.Id));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task TheAnswerFollowsGivingAndRemovingARole()
    {
        await using var app = await IdentityApp.StartAsync(containers);
        var tenant = await app.CreateTenantAsync("acme");
        var target = await UserSetup.CreateStaffAsync(app, tenant, "t@acme.test");
        using var client = app.CreateClient();
        var admin = IdentityApp.StaffToken(tenant.AdminUserId, tenant.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsync($"/users/{target}/roles/{IdentityRoles.Viewer}", admin)).StatusCode);
        Assert.Equal([IdentityRoles.Viewer], Roles(await RolesAsync(client, admin, target)));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/users/{target}/roles/{IdentityRoles.Viewer}", admin)).StatusCode);
        Assert.Empty(Roles(await RolesAsync(client, admin, target)));
    }

    private static async Task<JsonElement> RolesAsync(HttpClient client, string token, Guid target)
    {
        var response = await client.GetAsync($"/users/{target}/roles", token);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync(Cancellation)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }
}
