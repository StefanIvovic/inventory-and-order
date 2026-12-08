using System.Net;
using System.Text.Json;
using Inventory.Api.Authorization;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class WarehouseListTests(ContainersFixture containers)
{
    [Fact]
    public async Task PagesFollowCodeOrderWithACursorAndAnOptionalTotal()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        foreach (var code in Enumerable.Range(1, 23).Select(i => $"w-{i:D2}"))
        {
            await InsertAsync(app, code);
        }

        var first = await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, "/warehouses?size=10&includeTotal=true"));
        var second = await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, $"/warehouses?size=10&after={first.GetProperty("nextCursor").GetString()}"));
        var third = await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, $"/warehouses?size=10&after={second.GetProperty("nextCursor").GetString()}"));

        Assert.Equal(23, first.GetProperty("total").GetInt32());
        Assert.False(second.TryGetProperty("total", out _));
        Assert.Equal(Enumerable.Range(1, 23).Select(i => $"w-{i:D2}"), Codes(first).Concat(Codes(second)).Concat(Codes(third)));
        Assert.Equal(JsonValueKind.Null, third.GetProperty("nextCursor").ValueKind);
    }

    [Fact]
    public async Task TheDefaultPageSizeIs25()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        foreach (var code in Enumerable.Range(1, 26).Select(i => $"w-{i:D2}"))
        {
            await InsertAsync(app, code);
        }

        var page = await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, "/warehouses"));

        Assert.Equal(25, Codes(page).Count());
        Assert.Equal(JsonValueKind.String, page.GetProperty("nextCursor").ValueKind);
    }

    [Theory]
    [InlineData("?size=0")]
    [InlineData("?size=101")]
    [InlineData("?status=archived")]
    public async Task BadParametersAreValidationErrors(string query)
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(app, HttpMethod.Get, manager, "/warehouses" + query)).StatusCode);
    }

    [Fact]
    public async Task AMalformedCursorIs422()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, manager, "/warehouses?after=not-a-cursor"), HttpStatusCode.UnprocessableEntity, "invalid-cursor");
    }

    [Theory]
    [InlineData("mai", new[] { "MAIN-1", "main-2" })]
    [InlineData("MAIN-1", new[] { "MAIN-1" })]
    [InlineData("north", new[] { "dock-1" })]
    [InlineData("100%", new[] { "pct" })]
    [InlineData("u_", new string[0])]
    public async Task SearchMatchesCodeOrNamePrefixIgnoringCase(string q, string[] expected)
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        await CreateWithNameAsync(app, manager, "MAIN-1", "Main hall");
        await CreateWithNameAsync(app, manager, "main-2", "Second hall");
        await CreateWithNameAsync(app, manager, "dock-1", "North dock");
        await CreateWithNameAsync(app, manager, "pct", "100% bonded");
        await CreateWithNameAsync(app, manager, "ux1", "Plain");
        await InsertAsync(app, "main-3", tenant: "globex");

        var page = await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, $"/warehouses?q={Uri.EscapeDataString(q)}"));

        Assert.Equal(expected.Order(StringComparer.Ordinal), Codes(page).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task TheStatusFilterDefaultsToActive()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        await InsertAsync(app, "A");
        await InsertAsync(app, "B", active: false);

        Assert.Equal(["A"], Codes(await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, "/warehouses"))));
        Assert.Equal(["B"], Codes(await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, "/warehouses?status=inactive"))));
        Assert.Equal(["A", "B"], Codes(await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, "/warehouses?status=all"))));
    }

    [Fact]
    public async Task EachTenantListsOnlyItsOwnWarehouses()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        await InsertAsync(app, "A");
        await InsertAsync(app, "G", tenant: "globex");

        var page = await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, "/warehouses?status=all&includeTotal=true"));

        Assert.Equal(["A"], Codes(page));
        Assert.Equal(1, page.GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData(InventoryRoles.Manager, true)]
    [InlineData(InventoryRoles.Operator, false)]
    [InlineData(InventoryRoles.Viewer, false)]
    public async Task FlagsFollowPermissionsAndStatus(string role, bool canManage)
    {
        await using var app = await MigratedAsync();
        var user = await StaffAsync(app, role);
        await InsertAsync(app, "A", "Alpha");
        await InsertAsync(app, "B", "Beta", active: false);

        var page = await JsonAsync(await SendAsync(app, HttpMethod.Get, user, "/warehouses?status=all"));

        Assert.Equal(canManage, page.GetProperty("actions").GetProperty("canCreate").GetBoolean());
        Assert.Equal([$"A|Alpha|Somewhere 1|active|{canManage}|{canManage}", "B|Beta|Somewhere 1|inactive|False|False"], Rows(page));
    }

    [Fact]
    public async Task OneWarehouseIsReadByIdWithItsFlags()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var viewer = await StaffAsync(app, InventoryRoles.Viewer);
        var id = await CreateAsync(app, manager, "Main-1");

        var asManager = await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, $"/warehouses/{id}"));
        var asViewer = await JsonAsync(await SendAsync(app, HttpMethod.Get, viewer, $"/warehouses/{id}"));
        await DeactivateAsync(app, id);
        var inactive = await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, $"/warehouses/{id}"));

        Assert.Equal($"{id}|Main-1|Name Main-1|Somewhere 1|active|True|True", Row(asManager, withId: true));
        Assert.Equal($"{id}|Main-1|Name Main-1|Somewhere 1|active|False|False", Row(asViewer, withId: true));
        Assert.Equal($"{id}|Main-1|Name Main-1|Somewhere 1|inactive|False|False", Row(inactive, withId: true));
    }

    [Fact]
    public async Task AnUnknownOrAnotherTenantsWarehouseIsNotFound()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var other = await StaffAsync(app, tenant: "globex");
        var theirs = await CreateAsync(app, other, "G", tenant: "globex");

        foreach (var id in new[] { Guid.NewGuid(), theirs })
        {
            await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, manager, $"/warehouses/{id}"), HttpStatusCode.NotFound, "not-found");
        }
    }

    [Fact]
    public async Task ACallerWithoutTheViewPermissionIs403()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var id = await CreateAsync(app, manager, "A");
        var nobody = Guid.NewGuid();
        await app.AddLocalUserAsync(Tenant, nobody);

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, nobody, "/warehouses"), HttpStatusCode.Forbidden, "permission-denied");
        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, nobody, $"/warehouses/{id}"), HttpStatusCode.Forbidden, "permission-denied");
    }

    private static async Task CreateWithNameAsync(InventoryApp app, Guid caller, string code, string name)
    {
        var response = await SendAsync(app, HttpMethod.Post, caller, "/warehouses", new { code, name, address = "Somewhere 1" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static IEnumerable<string> Codes(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("code").GetString()!);

    private static IEnumerable<string> Rows(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => Row(i, withId: false));

    private static string Row(JsonElement item, bool withId)
    {
        var actions = item.GetProperty("actions");
        var row = $"{item.GetProperty("code")}|{item.GetProperty("name")}|{item.GetProperty("address")}|{item.GetProperty("status")}|{actions.GetProperty("canEdit").GetBoolean()}|{actions.GetProperty("canDeactivate").GetBoolean()}";
        return withId ? $"{item.GetProperty("id")}|{row}" : row;
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
