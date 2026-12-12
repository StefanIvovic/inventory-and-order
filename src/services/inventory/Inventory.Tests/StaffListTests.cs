using System.Net;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using static Inventory.Tests.StaffRolesApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class StaffListTests(ContainersFixture containers)
{
    [Fact]
    public async Task ListsTheTenantsActiveStaffWithTheirRolesOrderedByEmail()
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);
        var bea = await PersonAsync(app, "Bea@acme.test", [InventoryRoles.Viewer, InventoryRoles.Operator]);
        await PersonAsync(app, "al@acme.test");
        await PersonAsync(app, "cus@acme.test", userType: LocalUser.Customer);
        await PersonAsync(app, "dis@acme.test", [InventoryRoles.Viewer], disabled: true);
        await PersonAsync(app, "untyped@acme.test", userType: null);
        await PersonAsync(app, "g@globex.test", [InventoryRoles.Manager], tenant: "globex");

        var list = await ListAsync(app, manager, string.Empty);

        Assert.Equal(["al@acme.test", "Bea@acme.test", "m@acme.test"], Emails(list));
        var items = list.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(bea, items[1].GetProperty("id").GetGuid());
        Assert.Equal([InventoryRoles.Operator, InventoryRoles.Viewer], Roles(items[1]));
        Assert.Empty(Roles(items[0]));
        Assert.All(items, item => Assert.True(item.GetProperty("actions").GetProperty("canAssignRoles").GetBoolean()));
        Assert.Null(NextCursor(list));
    }

    [Theory]
    [InlineData("an", new[] { "ann@acme.test", "ANNA@acme.test" })]
    [InlineData(" AN ", new[] { "ann@acme.test", "ANNA@acme.test" })]
    [InlineData("a_", new[] { "a_b@acme.test" })]
    [InlineData("a%", new[] { "a%c@acme.test" })]
    [InlineData("zz", new string[0])]
    public async Task QIsAPrefixOfTheEmailIgnoringCaseAndMatchedLiterally(string q, string[] expected)
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);
        foreach (var email in new[] { "ann@acme.test", "ANNA@acme.test", "bob@acme.test", "a_b@acme.test", "axb@acme.test", "a%c@acme.test", "abc@acme.test" })
        {
            await PersonAsync(app, email);
        }

        await PersonAsync(app, null);

        var list = await ListAsync(app, manager, $"?q={Uri.EscapeDataString(q)}");

        Assert.Equal(expected, Emails(list));
    }

    [Theory]
    [InlineData("", 5)]
    [InlineData("&q=a", 2)]
    [InlineData($"&role={InventoryRoles.Viewer}", 3)]
    [InlineData($"&q=a&role={InventoryRoles.Viewer}", 1)]
    [InlineData("&q=zz", 0)]
    public async Task TheTotalCountsEveryMatchingPersonOnEveryPage(string filter, int expected)
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);
        await PersonAsync(app, "ann@acme.test", [InventoryRoles.Viewer]);
        await PersonAsync(app, "bob@acme.test", [InventoryRoles.Viewer]);
        await PersonAsync(app, "amy@acme.test");
        await PersonAsync(app, null, [InventoryRoles.Viewer]);
        await PersonAsync(app, "dis@acme.test", [InventoryRoles.Viewer], disabled: true);
        await PersonAsync(app, "op@globex.test", [InventoryRoles.Viewer], tenant: "globex");

        var first = await ListAsync(app, manager, "?size=1&includeTotal=true" + filter);
        Assert.Equal(expected, first.GetProperty("total").GetInt32());

        if (NextCursor(first) is { } after)
        {
            var second = await ListAsync(app, manager, $"?size=1&includeTotal=true&after={after}" + filter);
            Assert.Equal(expected, second.GetProperty("total").GetInt32());
        }
    }

    [Fact]
    public async Task TheTotalIsLeftOutUnlessAsked()
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);

        Assert.False((await ListAsync(app, manager, string.Empty)).TryGetProperty("total", out _));
        Assert.False((await ListAsync(app, manager, "?includeTotal=false")).TryGetProperty("total", out _));
    }

    [Fact]
    public async Task RoleFiltersAloneAndWithQ()
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);
        await PersonAsync(app, "ann@acme.test", [InventoryRoles.Operator]);
        await PersonAsync(app, "bob@acme.test", [InventoryRoles.Operator, InventoryRoles.Viewer]);
        await PersonAsync(app, "amy@acme.test", [InventoryRoles.Viewer]);
        await PersonAsync(app, null, [InventoryRoles.Operator]);
        await PersonAsync(app, "op@globex.test", [InventoryRoles.Operator], tenant: "globex");

        Assert.Equal(["ann@acme.test", "bob@acme.test", null], Emails(await ListAsync(app, manager, $"?role={InventoryRoles.Operator}")));
        Assert.Equal(["ann@acme.test"], Emails(await ListAsync(app, manager, $"?q=a&role={InventoryRoles.Operator}")));
    }

    [Fact]
    public async Task TheDefaultPageHas25People()
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "zz@acme.test", [InventoryRoles.Manager]);
        for (var i = 0; i < 25; i++)
        {
            await PersonAsync(app, $"p{i:00}@acme.test");
        }

        var list = await ListAsync(app, manager, string.Empty);

        Assert.Equal(25, Emails(list).Count);
        Assert.NotNull(NextCursor(list));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task PagesFollowEachOtherWithNoRepeatsOrGapsAndPeopleWithoutEmailComeLast(int size)
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);
        await PersonAsync(app, "a@acme.test");
        await PersonAsync(app, "b@acme.test");
        await PersonAsync(app, "c@acme.test", id: Guid.Parse("00000000-0000-0000-0000-000000000002"));
        await PersonAsync(app, "C@acme.test", id: Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var second = await PersonAsync(app, null, id: Guid.Parse("00000000-0000-0000-0000-000000000020"));
        var first = await PersonAsync(app, null, id: Guid.Parse("00000000-0000-0000-0000-000000000010"));

        var ids = new List<Guid>();
        var emails = new List<string?>();
        string? after = null;
        var pages = 0;
        do
        {
            var list = await ListAsync(app, manager, $"?size={size}" + (after is null ? string.Empty : $"&after={after}"));
            var items = list.GetProperty("items").EnumerateArray().ToList();
            Assert.InRange(items.Count, 1, size);
            ids.AddRange(items.Select(item => item.GetProperty("id").GetGuid()));
            emails.AddRange(items.Select(item => item.GetProperty("email").GetString()));
            after = NextCursor(list);
            pages++;
        }
        while (after is not null && pages < 10);

        Assert.Equal(["a@acme.test", "b@acme.test", "C@acme.test", "c@acme.test", "m@acme.test", null, null], emails);
        Assert.Equal([first, second], ids[^2..]);
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Equal((int)Math.Ceiling(7.0 / size), pages);
    }

    [Theory]
    [InlineData("?size=0", "size")]
    [InlineData("?size=101", "size")]
    [InlineData("?role=identity.administrator", "role")]
    public async Task InvalidInputIsAValidationError(string query, string field)
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);

        await AssertValidationAsync(await SendAsync(app, HttpMethod.Get, manager, "/staff" + query), field);
    }

    [Fact]
    public async Task AQLongerThanAnEmailIsAValidationError()
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);

        await AssertValidationAsync(await SendAsync(app, HttpMethod.Get, manager, "/staff?q=" + new string('a', 257)), "q");
    }

    [Theory]
    [InlineData("not-a-cursor")]
    [InlineData("e30")]
    public async Task AMalformedCursorIsRefused(string after)
    {
        await using var app = await MigratedAsync();
        var manager = await PersonAsync(app, "m@acme.test", [InventoryRoles.Manager]);

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, manager, $"/staff?after={after}"), HttpStatusCode.UnprocessableEntity, "invalid-cursor");
    }

    [Theory]
    [InlineData(InventoryRoles.Viewer)]
    [InlineData(InventoryRoles.Operator)]
    [InlineData(null)]
    public async Task OnlyThoseWhoMayAssignRolesMayList(string? role)
    {
        await using var app = await MigratedAsync();
        var caller = await PersonAsync(app, "x@acme.test", role is null ? [] : [role]);

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, caller, "/staff"), HttpStatusCode.Forbidden, "permission-denied");
    }

    private static async Task<System.Text.Json.JsonElement> ListAsync(InventoryApp app, Guid caller, string query)
    {
        var response = await SendAsync(app, HttpMethod.Get, caller, "/staff" + query);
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
