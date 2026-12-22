using System.Net;
using System.Text.Json;
using Order.Api.Authorization;
using Order.Api.Ordering;
using static Order.Tests.MyOrdersTests;
using static Order.Tests.OrderApi;

namespace Order.Tests;

public sealed class StaffOrdersTests(ContainersFixture containers)
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task TheListShowsEveryCustomersOrdersNewestFirstWithTheirEmail()
    {
        await using var app = await MigratedAsync();
        var viewer = await StaffAsync(app, OrderRoles.Viewer);
        await OrderAsync(app, Guid.NewGuid(), 1001, Start, 2, email: "ann@acme.test");
        await OrderAsync(app, Guid.NewGuid(), 1002, Start.AddHours(1), 1, OrderStatuses.ConfirmedValue.Id, email: "bob@acme.test");
        await OrderAsync(app, Guid.NewGuid(), 1003, Start.AddHours(2), 1, tenant: "globex");

        var page = await ListAsync(app, viewer, "?includeTotal=true");

        Assert.Equal(["1002|bob@acme.test|confirmed|1|10|EUR|False", "1001|ann@acme.test|waiting-for-stock|2|20|EUR|False"], Items(page));
        Assert.Equal(2, page.GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData("?status=confirmed", "1004,1002")]
    [InlineData("?status=all", "1004,1003,1002,1001")]
    [InlineData("?q=1003", "1003")]
    [InlineData("?q=%231003", "1003")]
    [InlineData("?q=100", "")]
    [InlineData("?q=bo", "1004,1002")]
    [InlineData("?q=BOB%40acme", "1004,1002")]
    [InlineData("?q=bo&status=confirmed", "1004,1002")]
    [InlineData("?q=ann&status=confirmed", "")]
    [InlineData("?q=99999999999999999999", "")]
    public async Task TheListFiltersByStatusAndSearchesByNumberOrEmail(string query, string expected)
    {
        await using var app = await MigratedAsync();
        var viewer = await StaffAsync(app, OrderRoles.Viewer);
        await OrderAsync(app, Guid.NewGuid(), 1001, Start, 1, email: "ann@acme.test");
        await OrderAsync(app, Guid.NewGuid(), 1002, Start.AddHours(1), 1, OrderStatuses.ConfirmedValue.Id, email: "bob@acme.test");
        await OrderAsync(app, Guid.NewGuid(), 1003, Start.AddHours(2), 1, OrderStatuses.RejectedValue.Id, email: "ann@acme.test");
        await OrderAsync(app, Guid.NewGuid(), 1004, Start.AddHours(3), 1, OrderStatuses.ConfirmedValue.Id, email: "bob@acme.test");

        var page = await ListAsync(app, viewer, query);

        Assert.Equal(expected, string.Join(",", Items(page).Select(i => i.Split('|')[0])));
    }

    [Fact]
    public async Task PagesFollowTheCursor()
    {
        await using var app = await MigratedAsync();
        var viewer = await StaffAsync(app, OrderRoles.Viewer);
        for (var i = 0; i < 5; i++)
        {
            await OrderAsync(app, Guid.NewGuid(), 1001 + i, Start.AddHours(i), 1);
        }

        var first = await ListAsync(app, viewer, "?size=3");
        var second = await ListAsync(app, viewer, $"?size=3&after={first.GetProperty("nextCursor").GetString()}");

        Assert.Equal("1005,1004,1003", string.Join(",", Items(first).Select(i => i.Split('|')[0])));
        Assert.Equal("1002,1001", string.Join(",", Items(second).Select(i => i.Split('|')[0])));
        Assert.Equal(JsonValueKind.Null, second.GetProperty("nextCursor").ValueKind);
    }

    [Theory]
    [InlineData("?size=0", "size")]
    [InlineData("?size=101", "size")]
    [InlineData("?status=shipped", "status")]
    public async Task ABadSizeOrStatusIsRefused(string query, string field)
    {
        await using var app = await MigratedAsync();
        var viewer = await StaffAsync(app, OrderRoles.Viewer);

        await AssertValidationAsync(await SendAsync(app, HttpMethod.Get, viewer, "/orders" + query), field);
    }

    [Fact]
    public async Task ATooLongSearchAndABadCursorAreRefused()
    {
        await using var app = await MigratedAsync();
        var viewer = await StaffAsync(app, OrderRoles.Viewer);

        await AssertValidationAsync(await SendAsync(app, HttpMethod.Get, viewer, "/orders?q=" + new string('a', 257)), "q");
        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, viewer, "/orders?after=nonsense"), HttpStatusCode.UnprocessableEntity, "invalid-cursor");
    }

    [Fact]
    public async Task OnlyAManagerMayCancelAndOnlyAConfirmedOrder()
    {
        await using var app = await MigratedAsync();
        var viewer = await StaffAsync(app, OrderRoles.Viewer);
        var manager = await StaffAsync(app, OrderRoles.Manager);
        var confirmed = await OrderAsync(app, Guid.NewGuid(), 1001, Start, 1, OrderStatuses.ConfirmedValue.Id);
        await OrderAsync(app, Guid.NewGuid(), 1002, Start.AddHours(1), 1);

        Assert.Equal(["1002|False", "1001|True"], Items(await ListAsync(app, manager, "")).Select(i => $"{i.Split('|')[0]}|{i.Split('|')[^1]}"));
        Assert.All(Items(await ListAsync(app, viewer, "")), i => Assert.EndsWith("|False", i, StringComparison.Ordinal));

        var asManager = await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, $"/orders/{confirmed}"));
        var asViewer = await JsonAsync(await SendAsync(app, HttpMethod.Get, viewer, $"/orders/{confirmed}"));
        Assert.True(asManager.GetProperty("actions").GetProperty("canCancel").GetBoolean());
        Assert.False(asViewer.GetProperty("actions").GetProperty("canCancel").GetBoolean());
    }

    [Fact]
    public async Task TheDetailCarriesTheEmailAndAnotherShopsOrderIsNotFound()
    {
        await using var app = await MigratedAsync();
        var viewer = await StaffAsync(app, OrderRoles.Viewer);
        var mine = await OrderAsync(app, Guid.NewGuid(), 1001, Start, 2, email: "ann@acme.test");
        var theirs = await OrderAsync(app, Guid.NewGuid(), 1001, Start, 2, tenant: "globex");

        var order = await JsonAsync(await SendAsync(app, HttpMethod.Get, viewer, $"/orders/{mine}"));

        Assert.Equal("ann@acme.test", order.GetProperty("customerEmail").GetString());
        Assert.Equal([$"1|{MyOrdersTests.Product}|A-1|Lamp|10|2|20|null"], order.GetProperty("lines").EnumerateArray().Select(PlaceOrderTests.Line));
        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, viewer, $"/orders/{theirs}"), HttpStatusCode.NotFound, "not-found");
    }

    [Fact]
    public async Task CustomersAreRefused()
    {
        await using var app = await MigratedAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), "/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), $"/orders/{Guid.NewGuid()}")).StatusCode);
    }

    internal static async Task<JsonElement> ListAsync(OrderApp app, Guid staff, string query)
    {
        var response = await SendAsync(app, HttpMethod.Get, staff, "/orders" + query);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    private static List<string> Items(JsonElement page) =>
    [
        .. page.GetProperty("items").EnumerateArray().Select(i =>
            $"{i.GetProperty("number").GetInt64()}|{i.GetProperty("customerEmail").GetString()}|{i.GetProperty("status").GetString()}|{i.GetProperty("units").GetInt32()}|{i.GetProperty("total").GetDecimal():0.####}|{i.GetProperty("currency").GetString()}|{i.GetProperty("actions").GetProperty("canCancel").GetBoolean()}"),
    ];

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
