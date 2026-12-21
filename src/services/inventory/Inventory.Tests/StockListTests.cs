using System.Net;
using System.Text.Json;
using Inventory.Api.Authorization;
using static Inventory.Tests.StockApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class StockListTests(ContainersFixture containers)
{
    [Fact]
    public async Task RowsFollowSkuThenWarehouseCodeWithACursorAndAnOptionalTotal()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var north = await WarehouseAsync(app, "north");
        var south = await WarehouseAsync(app, "South");
        foreach (var sku in new[] { "b-2", "A-1", "c-3" })
        {
            var product = await ProductAsync(app, sku);
            await ReceivedAsync(app, manager, product, south, 1);
            await ReceivedAsync(app, manager, product, north, 2);
        }

        var first = await PageAsync(await SendAsync(app, HttpMethod.Get, manager, "/stock?size=4&includeTotal=true"));
        var second = await PageAsync(await SendAsync(app, HttpMethod.Get, manager, $"/stock?size=4&after={first.GetProperty("nextCursor").GetString()}"));

        Assert.Equal(6, first.GetProperty("total").GetInt32());
        Assert.False(second.TryGetProperty("total", out _));
        Assert.Equal(["A-1|north|2", "A-1|South|1", "b-2|north|2", "b-2|South|1", "c-3|north|2", "c-3|South|1"], Rows(first).Concat(Rows(second)));
        Assert.Equal(JsonValueKind.Null, second.GetProperty("nextCursor").ValueKind);
    }

    [Fact]
    public async Task AnItemCarriesTheProductAndWarehouse()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var product = await ProductAsync(app, "Sku-1", name: "Desk lamp");
        await ReceivedAsync(app, manager, product, warehouse, 4);

        var item = (await PageAsync(await SendAsync(app, HttpMethod.Get, manager, "/stock"))).GetProperty("items")[0];

        Assert.Equal(
            $"{product}|Sku-1|Desk lamp|{warehouse}|Main-1|4|True",
            $"{item.GetProperty("productId")}|{item.GetProperty("sku")}|{item.GetProperty("productName")}|{item.GetProperty("warehouseId")}|{item.GetProperty("warehouseCode")}|{item.GetProperty("onHand")}|{item.GetProperty("actions").GetProperty("canAdjust")}");
    }

    [Fact]
    public async Task AnItemCarriesWhatIsReservedAndAvailableForTheWholeProduct()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var north = await WarehouseAsync(app, "North");
        var south = await WarehouseAsync(app, "South");
        var product = await ProductAsync(app, "Sku-1");
        await ReceivedAsync(app, manager, product, north, 4);
        await ReceivedAsync(app, manager, product, south, 2);
        await app.ExecuteAsync("UPDATE product_stock SET \"Reserved\" = 5 WHERE \"ProductId\" = @product", ("product", product));

        var page = await PageAsync(await SendAsync(app, HttpMethod.Get, manager, "/stock"));

        Assert.Equal(
            ["North|4|5|1", "South|2|5|1"],
            page.GetProperty("items").EnumerateArray().Select(i => $"{i.GetProperty("warehouseCode")}|{i.GetProperty("onHand")}|{i.GetProperty("reserved")}|{i.GetProperty("available")}"));
    }

    [Fact]
    public async Task TheDefaultPageSizeIs25()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        foreach (var i in Enumerable.Range(1, 26))
        {
            await ReceivedAsync(app, manager, await ProductAsync(app, $"S-{i:D2}"), warehouse, 1);
        }

        var page = await PageAsync(await SendAsync(app, HttpMethod.Get, manager, "/stock"));

        Assert.Equal(25, Rows(page).Count());
        Assert.Equal(JsonValueKind.String, page.GetProperty("nextCursor").ValueKind);
    }

    [Theory]
    [InlineData("?size=0")]
    [InlineData("?size=101")]
    public async Task BadParametersAreValidationErrors(string query)
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(app, HttpMethod.Get, manager, "/stock" + query)).StatusCode);
    }

    [Fact]
    public async Task AMalformedCursorIs422()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, manager, "/stock?after=not-a-cursor"), HttpStatusCode.UnprocessableEntity, "invalid-cursor");
    }

    [Theory]
    [InlineData("lam", new[] { "LAMP-1", "lamp-2" })]
    [InlineData("LAMP-1", new[] { "LAMP-1" })]
    [InlineData("desk", new[] { "CH-1" })]
    [InlineData("100%", new[] { "PCT" })]
    [InlineData("l_", new string[0])]
    public async Task SearchMatchesSkuOrProductNamePrefixIgnoringCase(string q, string[] expected)
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        foreach (var (sku, name) in new[] { ("LAMP-1", "Floor lamp"), ("lamp-2", "Table lamp"), ("CH-1", "Desk chair"), ("PCT", "100% wool") })
        {
            await ReceivedAsync(app, manager, await ProductAsync(app, sku, name: name), warehouse, 1);
        }

        var page = await PageAsync(await SendAsync(app, HttpMethod.Get, manager, $"/stock?q={Uri.EscapeDataString(q)}"));

        Assert.Equal(expected.Order(StringComparer.OrdinalIgnoreCase), page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("sku").GetString()!));
    }

    [Fact]
    public async Task AWarehouseFilterShowsOnlyThatWarehouse()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var north = await WarehouseAsync(app, "North");
        var south = await WarehouseAsync(app, "South");
        var product = await ProductAsync(app);
        await ReceivedAsync(app, manager, product, north, 1);
        await ReceivedAsync(app, manager, product, south, 2);

        var page = await PageAsync(await SendAsync(app, HttpMethod.Get, manager, $"/stock?warehouseId={south}&includeTotal=true"));
        var unknown = await PageAsync(await SendAsync(app, HttpMethod.Get, manager, $"/stock?warehouseId={Guid.NewGuid()}"));

        Assert.Equal(["SKU-1|South|2"], Rows(page));
        Assert.Equal(1, page.GetProperty("total").GetInt32());
        Assert.Empty(Rows(unknown));
    }

    [Fact]
    public async Task RowsAtZeroAreListedAndAnInactiveWarehouseCannotBeAdjusted()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var product = await ProductAsync(app);
        await ReceivedAsync(app, manager, product, warehouse, 2);
        await AdjustAsync(app, manager, new { productId = product, warehouseId = warehouse, quantity = -2, reason = "lost" }, Guid.NewGuid().ToString());
        await SendAsync(app, HttpMethod.Post, manager, $"/warehouses/{warehouse}/deactivate");

        var item = (await PageAsync(await SendAsync(app, HttpMethod.Get, manager, "/stock"))).GetProperty("items")[0];

        Assert.Equal("0|False", $"{item.GetProperty("onHand")}|{item.GetProperty("actions").GetProperty("canAdjust")}");
    }

    [Theory]
    [InlineData(InventoryRoles.Viewer, false)]
    [InlineData(InventoryRoles.Operator, true)]
    [InlineData(InventoryRoles.Manager, true)]
    public async Task ActionFlagsFollowTheRole(string role, bool canChange)
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var user = await StaffAsync(app, role);
        var warehouse = await WarehouseAsync(app, "Main-1");
        await ReceivedAsync(app, manager, await ProductAsync(app), warehouse, 1);

        var page = await PageAsync(await SendAsync(app, HttpMethod.Get, user, "/stock"));

        Assert.Equal(
            $"{canChange}|{canChange}",
            $"{page.GetProperty("actions").GetProperty("canReceive")}|{page.GetProperty("items")[0].GetProperty("actions").GetProperty("canAdjust")}");
    }

    [Fact]
    public async Task EachTenantSeesOnlyItsOwnStock()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var theirs = await StaffAsync(app, tenant: "globex");
        await ReceivedAsync(app, manager, await ProductAsync(app, "OURS"), await WarehouseAsync(app, "Main-1"), 1);
        var theirProduct = await ProductAsync(app, "THEIRS", tenant: "globex");
        var theirWarehouse = await WarehouseAsync(app, "Main-1", tenant: "globex");
        Assert.Equal(HttpStatusCode.Created, (await ReceiveAsync(app, theirs, new { productId = theirProduct, warehouseId = theirWarehouse, quantity = 1 }, Guid.NewGuid().ToString(), "globex")).StatusCode);

        var page = await PageAsync(await SendAsync(app, HttpMethod.Get, manager, "/stock?includeTotal=true"));

        Assert.Equal(["OURS|Main-1|1"], Rows(page));
        Assert.Equal(1, page.GetProperty("total").GetInt32());
    }

    private static async Task<JsonElement> PageAsync(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return await JsonAsync(response);
    }

    private static IEnumerable<string> Rows(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => $"{i.GetProperty("sku")}|{i.GetProperty("warehouseCode")}|{i.GetProperty("onHand")}");

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
