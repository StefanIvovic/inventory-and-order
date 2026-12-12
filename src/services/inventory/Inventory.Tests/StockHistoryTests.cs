using System.Net;
using System.Text.Json;
using Identity.Contracts;
using Inventory.Api.Authorization;
using static Inventory.Tests.StockApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class StockHistoryTests(ContainersFixture containers)
{
    [Fact]
    public async Task EntriesComeNewestFirstWithTheirFields()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        await app.InvokeAsync(Tenant, new UserRegistered(operatorId, Tenant, "staff", "op@acme.test"));
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var (received, _) = await ReceivedAsync(app, operatorId, product, warehouse, 5);
        await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = -2, reason = "damaged" }, Guid.NewGuid().ToString());

        var page = await PageAsync(await SendAsync(app, HttpMethod.Get, operatorId, $"/stock/{product}/{warehouse}/entries"));

        var items = page.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal("adjusted|-2|damaged|3|op@acme.test", Row(items[0]));
        Assert.Equal($"{received}|received|5||5|op@acme.test", $"{items[1].GetProperty("id")}|{Row(items[1])}");
        Assert.False(items[1].TryGetProperty("reason", out _));
        Assert.True(items[0].GetProperty("at").GetDateTimeOffset() >= items[1].GetProperty("at").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, page.GetProperty("nextCursor").ValueKind);
    }

    [Fact]
    public async Task PagesFollowTheCursorAndTheQuantitiesSumToTheOnHand()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var otherWarehouse = await WarehouseAsync(app, "Other-1");
        long onHand = 0;
        foreach (var quantity in Enumerable.Range(1, 7))
        {
            (_, onHand) = await ReceivedAsync(app, operatorId, product, warehouse, quantity);
        }

        await ReceivedAsync(app, operatorId, product, otherWarehouse, 100);

        var first = await PageAsync(await SendAsync(app, HttpMethod.Get, operatorId, $"/stock/{product}/{warehouse}/entries?size=3"));
        var second = await PageAsync(await SendAsync(app, HttpMethod.Get, operatorId, $"/stock/{product}/{warehouse}/entries?size=3&after={first.GetProperty("nextCursor").GetString()}"));
        var third = await PageAsync(await SendAsync(app, HttpMethod.Get, operatorId, $"/stock/{product}/{warehouse}/entries?size=3&after={second.GetProperty("nextCursor").GetString()}"));

        var quantities = new[] { first, second, third }.SelectMany(p => p.GetProperty("items").EnumerateArray()).Select(i => i.GetProperty("quantity").GetInt64()).ToList();
        Assert.Equal([7L, 6, 5, 4, 3, 2, 1], quantities);
        Assert.Equal(onHand, quantities.Sum());
        Assert.Equal(JsonValueKind.Null, third.GetProperty("nextCursor").ValueKind);
    }

    [Theory]
    [InlineData("", "5,-1,-2,3,1")]
    [InlineData("?q=op", "5,-2,1")]
    [InlineData("?q=%20OP%20", "5,-2,1")]
    [InlineData("?q=o_", "")]
    [InlineData("?kind=received", "5,3,1")]
    [InlineData("?kind=adjusted", "-1,-2")]
    [InlineData("?reason=damaged", "-2")]
    [InlineData("?kind=adjusted&reason=lost", "-1")]
    [InlineData("?q=lead&kind=received", "3")]
    [InlineData("?kind=received&reason=lost", "")]
    public async Task SearchKindAndReasonFilterAndTheTotalCountsThem(string query, string expected)
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var leadId = await StaffAsync(app, InventoryRoles.Operator);
        var strangerId = await StaffAsync(app, InventoryRoles.Operator);
        await app.InvokeAsync(Tenant, new UserRegistered(operatorId, Tenant, "staff", "op@acme.test"));
        await app.InvokeAsync(Tenant, new UserRegistered(leadId, Tenant, "staff", "lead@acme.test"));
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        await ReceivedAsync(app, operatorId, product, warehouse, 1);
        await ReceivedAsync(app, leadId, product, warehouse, 3);
        await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = -2, reason = "damaged" }, Guid.NewGuid().ToString());
        await AdjustAsync(app, strangerId, new { productId = product, warehouseId = warehouse, quantity = -1, reason = "lost" }, Guid.NewGuid().ToString());
        await ReceivedAsync(app, operatorId, product, warehouse, 5);
        var separator = query.Length == 0 ? "?" : "&";

        var first = await PageAsync(await SendAsync(app, HttpMethod.Get, operatorId, $"/stock/{product}/{warehouse}/entries{query}{separator}size=2&includeTotal=true"));
        var quantities = first.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("quantity").GetInt64()).ToList();
        if (first.GetProperty("nextCursor").GetString() is { } after)
        {
            var rest = await PageAsync(await SendAsync(app, HttpMethod.Get, operatorId, $"/stock/{product}/{warehouse}/entries{query}{separator}size=100&includeTotal=true&after={after}"));
            Assert.Equal(first.GetProperty("total").GetInt32(), rest.GetProperty("total").GetInt32());
            quantities.AddRange(rest.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("quantity").GetInt64()));
        }

        Assert.Equal(expected, string.Join(',', quantities));
        Assert.Equal(quantities.Count, first.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task TheTotalIsLeftOutUnlessAsked()
    {
        await using var app = await MigratedAsync();
        var (viewer, product, warehouse) = await StockedAsync(app);

        Assert.False((await PageAsync(await SendAsync(app, HttpMethod.Get, viewer, $"/stock/{product}/{warehouse}/entries"))).TryGetProperty("total", out _));
    }

    [Theory]
    [InlineData("?kind=moved", "kind")]
    [InlineData("?reason=stolen", "reason")]
    [InlineData("?reason=received", "reason")]
    public async Task UnknownKindsAndReasonsAreValidationErrors(string query, string field)
    {
        await using var app = await MigratedAsync();
        var (viewer, product, warehouse) = await StockedAsync(app);

        var response = await SendAsync(app, HttpMethod.Get, viewer, $"/stock/{product}/{warehouse}/entries{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await JsonAsync(response)).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task AnUnknownEmailIsNull()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        await ReceivedAsync(app, operatorId, product, warehouse, 1);

        var item = (await PageAsync(await SendAsync(app, HttpMethod.Get, operatorId, $"/stock/{product}/{warehouse}/entries"))).GetProperty("items")[0];

        Assert.Equal(JsonValueKind.Null, item.GetProperty("userEmail").ValueKind);
    }

    [Theory]
    [InlineData("?size=0")]
    [InlineData("?size=101")]
    public async Task BadSizesAreValidationErrors(string query)
    {
        await using var app = await MigratedAsync();
        var (viewer, product, warehouse) = await StockedAsync(app);

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(app, HttpMethod.Get, viewer, $"/stock/{product}/{warehouse}/entries{query}")).StatusCode);
    }

    [Fact]
    public async Task AMalformedCursorIs422()
    {
        await using var app = await MigratedAsync();
        var (viewer, product, warehouse) = await StockedAsync(app);

        await AssertProblemAsync(
            await SendAsync(app, HttpMethod.Get, viewer, $"/stock/{product}/{warehouse}/entries?after=not-a-cursor"),
            HttpStatusCode.UnprocessableEntity,
            "invalid-cursor");
    }

    [Fact]
    public async Task UnknownOrAnotherTenantsStockIsNotFound()
    {
        await using var app = await MigratedAsync();
        var (viewer, product, warehouse) = await StockedAsync(app);
        var (_, theirProduct, theirWarehouse) = await StockedAsync(app, "globex");

        foreach (var path in new[] { $"{Guid.NewGuid()}/{warehouse}", $"{product}/{Guid.NewGuid()}", $"{theirProduct}/{theirWarehouse}" })
        {
            await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, viewer, $"/stock/{path}/entries"), HttpStatusCode.NotFound, "not-found");
        }
    }

    [Fact]
    public async Task AViewerSeesTheHistory()
    {
        await using var app = await MigratedAsync();
        var (viewer, product, warehouse) = await StockedAsync(app);

        var page = await PageAsync(await SendAsync(app, HttpMethod.Get, viewer, $"/stock/{product}/{warehouse}/entries"));

        Assert.Single(page.GetProperty("items").EnumerateArray());
    }

    private static async Task<(Guid Viewer, Guid Product, Guid Warehouse)> StockedAsync(InventoryApp app, string tenant = Tenant)
    {
        var manager = await StaffAsync(app, tenant: tenant);
        var viewer = await StaffAsync(app, InventoryRoles.Viewer, tenant);
        var product = await ProductAsync(app, tenant: tenant);
        var warehouse = await WarehouseAsync(app, "Main-1", tenant: tenant);
        var response = await ReceiveAsync(app, manager, new { productId = product, warehouseId = warehouse, quantity = 1 }, Guid.NewGuid().ToString(), tenant);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (viewer, product, warehouse);
    }

    private static string Row(JsonElement item) =>
        $"{item.GetProperty("kind")}|{item.GetProperty("quantity")}|{(item.TryGetProperty("reason", out var reason) ? reason.GetString() : "")}|{item.GetProperty("onHandAfter")}|{item.GetProperty("userEmail")}";

    private static async Task<JsonElement> PageAsync(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return await JsonAsync(response);
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
