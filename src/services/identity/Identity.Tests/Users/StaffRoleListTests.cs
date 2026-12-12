using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Identity.Api.Authorization;
using Identity.Api.Users;
using static Identity.Tests.Users.StaffListPagingTests;

namespace Identity.Tests.Users;

public sealed class StaffRoleListTests(ContainersFixture containers)
{
    private static readonly int[] ActiveOfTwelve = [1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 12];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ListsTheTenantsActiveStaffWithTheirRolesOrderedByEmail()
    {
        await using var acme = await AcmeAsync(12, viewers: 3);
        await acme.App.CreateUserAsync("shopper@mail.test", "Shopper#Pass1", acme.Tenant.Id, UserTypes.Customer);
        var globex = await acme.App.CreateTenantAsync("globex");
        await StaffSeed.InsertAsync(acme.Database, globex.Id, "globex.test", 3);

        var list = await PageAsync(acme, string.Empty);

        Assert.Equal(["admin@acme.test", .. ActiveOfTwelve.Select(Email)], Emails(list));
        var items = list.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(acme.Tenant.AdminUserId, items[0].GetProperty("id").GetGuid());
        Assert.Equal([IdentityRoles.Administrator], Roles(items[0]));
        Assert.Equal([IdentityRoles.Viewer], Roles(items[1]));
        Assert.Empty(Roles(items[4]));
        Assert.All(items, item => Assert.True(item.GetProperty("actions").GetProperty("canAssignRoles").GetBoolean()));
        Assert.Equal(JsonValueKind.Null, list.GetProperty("nextCursor").ValueKind);
    }

    [Theory]
    [InlineData("?q=u-001", new[] { 11, 12 })]
    [InlineData("?q=%20U-001%20", new[] { 11, 12 })]
    [InlineData("?role=identity.viewer", new[] { 1, 2, 3 })]
    [InlineData("?q=u-000&role=identity.viewer", new[] { 1, 2, 3 })]
    [InlineData("?q=u_", new int[0])]
    [InlineData("?q=u%25", new int[0])]
    [InlineData("?q=nobody", new int[0])]
    public async Task FiltersCombine(string query, int[] expected)
    {
        await using var acme = await AcmeAsync(12, viewers: 3);

        Assert.Equal(expected.Select(Email), Emails(await PageAsync(acme, query)));
    }

    [Theory]
    [InlineData("", 12)]
    [InlineData("&q=u-001", 2)]
    [InlineData("&role=identity.viewer", 3)]
    [InlineData("&q=nobody", 0)]
    public async Task TheTotalCountsEveryMatchingPersonOnEveryPage(string filter, int expected)
    {
        await using var acme = await AcmeAsync(12, viewers: 3);

        var first = await PageAsync(acme, "?size=2&includeTotal=true" + filter);
        Assert.Equal(expected, first.GetProperty("total").GetInt32());

        if (first.GetProperty("nextCursor").GetString() is { } after)
        {
            var second = await PageAsync(acme, $"?size=2&includeTotal=true&after={after}" + filter);
            Assert.Equal(expected, second.GetProperty("total").GetInt32());
        }
    }

    [Fact]
    public async Task TheTotalIsLeftOutUnlessAsked()
    {
        await using var acme = await AcmeAsync(3);

        Assert.False((await PageAsync(acme, string.Empty)).TryGetProperty("total", out _));
        Assert.False((await PageAsync(acme, "?includeTotal=false")).TryGetProperty("total", out _));
    }

    [Fact]
    public async Task TheDefaultPageHas25People()
    {
        await using var acme = await AcmeAsync(30);

        var list = await PageAsync(acme, string.Empty);

        Assert.Equal(25, Emails(list).Length);
        Assert.NotNull(list.GetProperty("nextCursor").GetString());
    }

    [Fact]
    public async Task PagesFollowEachOtherWithNoRepeatsOrGaps()
    {
        await using var acme = await AcmeAsync(12);
        var seen = new List<string>();
        string? after = null;

        do
        {
            var page = await PageAsync(acme, after is null ? "?size=5" : $"?size=5&after={after}");
            seen.AddRange(Emails(page));
            after = page.GetProperty("nextCursor").GetString();
        }
        while (after is not null);

        Assert.Equal(["admin@acme.test", .. ActiveOfTwelve.Select(Email)], seen);
    }

    [Theory]
    [InlineData("?size=0", "size")]
    [InlineData("?size=101", "size")]
    [InlineData("?role=identity.platform-administrator", "role")]
    [InlineData("?role=inventory.manager", "role")]
    public async Task InvalidInputIsAValidationError(string query, string field)
    {
        await using var acme = await AcmeAsync(0);

        var response = await acme.Client.GetAsync("/staff" + query, acme.AdminToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("validation-failed", problem.GetProperty("code").GetString());
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.ToString());
    }

    [Fact]
    public async Task AQLongerThanAnEmailIsAValidationError()
    {
        await using var acme = await AcmeAsync(0);

        var response = await acme.Client.GetAsync("/staff?q=" + new string('a', 257), acme.AdminToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("not-a-cursor")]
    [InlineData("e30")]
    public async Task AMalformedCursorIsRefused(string after)
    {
        await using var acme = await AcmeAsync(0);

        var response = await acme.Client.GetAsync($"/staff?after={after}", acme.AdminToken);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("invalid-cursor", (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(IdentityRoles.Viewer)]
    [InlineData(null)]
    public async Task OnlyThoseWhoMayAssignRolesMayList(string? role)
    {
        await using var acme = await AcmeAsync(0);
        var caller = await UserSetup.CreateStaffAsync(acme.App, acme.Tenant, "caller@acme.test", role);

        var response = await acme.Client.GetAsync("/staff", IdentityApp.StaffToken(caller, acme.Tenant.Id));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    internal static string?[] Roles(JsonElement person) =>
        [.. person.GetProperty("roles").EnumerateArray().Select(r => r.GetString())];

    private static async Task<JsonElement> PageAsync(Acme acme, string query)
    {
        var response = await acme.Client.GetAsync("/staff" + query, acme.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync(Cancellation)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    private async Task<Acme> AcmeAsync(int staff, int viewers = 0)
    {
        var database = await containers.Postgres.CreateDatabaseAsync(Cancellation);
        var app = await IdentityApp.StartAsync(containers, database);
        var tenant = await app.CreateTenantAsync("acme");
        await StaffSeed.InsertAsync(database, tenant.Id, "acme.test", staff, disabledEvery: 10, viewers: viewers);
        return new Acme(app, tenant, database);
    }

    internal sealed record Acme(IdentityApp App, CreatedTenant Tenant, string Database) : IAsyncDisposable
    {
        public HttpClient Client { get; } = App.CreateClient();

        public string AdminToken => IdentityApp.StaffToken(Tenant.AdminUserId, Tenant.Id);

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.DisposeAsync();
        }
    }
}
