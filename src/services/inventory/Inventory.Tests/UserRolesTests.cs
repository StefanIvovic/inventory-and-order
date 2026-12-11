using System.Net;
using System.Text.Json;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using static Inventory.Tests.StaffRolesApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class UserRolesTests(ContainersFixture containers)
{
    [Fact]
    public async Task AnswersThePersonsEmailAndRoles()
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);
        var bea = await PersonAsync(app, "bea@acme.test", [InventoryRoles.Viewer, InventoryRoles.Operator]);

        var person = await RolesAsync(app, manager, bea);

        Assert.Equal(bea, person.GetProperty("id").GetGuid());
        Assert.Equal("bea@acme.test", person.GetProperty("email").GetString());
        Assert.Equal([InventoryRoles.Operator, InventoryRoles.Viewer], Roles(person));
        Assert.True(person.GetProperty("actions").GetProperty("canAssignRoles").GetBoolean());
    }

    [Fact]
    public async Task APersonWithNoEmailYetHasANullEmail()
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);
        var person = await PersonAsync(app, null);

        Assert.Equal(JsonValueKind.Null, (await RolesAsync(app, manager, person)).GetProperty("email").ValueKind);
    }

    [Fact]
    public async Task ADisabledPersonIsShownButTheirRolesCannotBeAssigned()
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);
        var gone = await PersonAsync(app, "gone@acme.test", [InventoryRoles.Viewer], disabled: true);

        var person = await RolesAsync(app, manager, gone);

        Assert.Equal([InventoryRoles.Viewer], Roles(person));
        Assert.False(person.GetProperty("actions").GetProperty("canAssignRoles").GetBoolean());
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("customer")]
    [InlineData("other-tenant")]
    public async Task AnyoneButTheTenantsStaffIsNotFound(string target)
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);
        var id = target switch
        {
            "customer" => await PersonAsync(app, "c@acme.test", userType: LocalUser.Customer),
            "other-tenant" => await PersonAsync(app, "g@globex.test", tenant: "globex"),
            _ => Guid.NewGuid(),
        };

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, manager, $"/users/{id}/roles"), HttpStatusCode.NotFound, "not-found");
    }

    [Theory]
    [InlineData(InventoryRoles.Viewer)]
    [InlineData(InventoryRoles.Operator)]
    [InlineData(null)]
    public async Task OnlyThoseWhoMayAssignRolesMayRead(string? role)
    {
        await using var app = await MigratedAsync();
        var caller = await PersonAsync(app, "x@acme.test", role is null ? [] : [role]);
        var target = await PersonAsync(app, "t@acme.test");

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, caller, $"/users/{target}/roles"), HttpStatusCode.Forbidden, "permission-denied");
    }

    [Fact]
    public async Task TheAnswerFollowsGivingAndRemovingARole()
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);
        var target = await PersonAsync(app, "t@acme.test");

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Put, manager, $"/users/{target}/roles/{InventoryRoles.Operator}")).StatusCode);
        Assert.Equal([InventoryRoles.Operator], Roles(await RolesAsync(app, manager, target)));

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Delete, manager, $"/users/{target}/roles/{InventoryRoles.Operator}")).StatusCode);
        Assert.Empty(Roles(await RolesAsync(app, manager, target)));
    }

    private static async Task<JsonElement> RolesAsync(InventoryApp app, Guid caller, Guid target)
    {
        var response = await SendAsync(app, HttpMethod.Get, caller, $"/users/{target}/roles");
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)}");
        return await JsonAsync(response);
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
