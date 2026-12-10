using System.Net;
using System.Text.Json;
using Inventory.Api.Authorization;
using static Inventory.Tests.ProductCopyEventTests;
using static Inventory.Tests.StockApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class ProductSearchTests(ContainersFixture containers)
{
    [Fact]
    public async Task AnItemCarriesTheIdSkuAndName()
    {
        await using var app = await MigratedAsync();
        var user = await StaffAsync(app);
        var product = await ProductAsync(app, "Mug-Red", name: "Red mug");

        var item = (await SearchAsync(app, user)).GetProperty("items")[0];

        Assert.Equal($"{product}|Mug-Red|Red mug", $"{item.GetProperty("id")}|{item.GetProperty("sku")}|{item.GetProperty("name")}");
    }

    [Theory]
    [InlineData("mug", new[] { "MUG-BLUE", "mug-red" })]
    [InlineData(" MUG-R ", new[] { "mug-red" })]
    [InlineData("red", new[] { "CUP-1", "mug-red" })]
    [InlineData("r", new[] { "CUP-1", "mug-red", "R-1" })]
    [InlineData("100%", new[] { "PCT" })]
    [InlineData("m_", new string[0])]
    [InlineData("cup red", new string[0])]
    [InlineData("", new[] { "CUP-1", "MUG-BLUE", "mug-red", "PCT", "R-1" })]
    [InlineData(" ", new[] { "CUP-1", "MUG-BLUE", "mug-red", "PCT", "R-1" })]
    public async Task SearchMatchesSkuOrNamePrefixIgnoringCaseInSkuOrder(string q, string[] expected)
    {
        await using var app = await MigratedAsync();
        var user = await StaffAsync(app);
        foreach (var (sku, name) in new[] { ("mug-red", "Red mug"), ("MUG-BLUE", "Blue mug"), ("CUP-1", "red cup"), ("PCT", "100% wool"), ("R-1", "Rug") })
        {
            await ProductAsync(app, sku, name: name);
        }

        Assert.Equal(expected, Skus(await SearchAsync(app, user, $"?q={Uri.EscapeDataString(q)}")));
    }

    [Fact]
    public async Task AnArchivedProductIsLeftOutUntilItIsRestored()
    {
        await using var app = await MigratedAsync();
        var user = await StaffAsync(app);
        await ProductAsync(app, "MUG-RED");
        var old = await ProductAsync(app, "MUG-OLD", active: false);

        Assert.Equal(["MUG-RED"], Skus(await SearchAsync(app, user)));
        Assert.Equal(["MUG-RED"], Skus(await SearchAsync(app, user, "?q=mug")));

        await app.InvokeAsync(Tenant, Event("restored", old, 3, "MUG-OLD", "Old mug"));

        Assert.Equal(["MUG-OLD", "MUG-RED"], Skus(await SearchAsync(app, user, "?q=mug")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("&q=s-")]
    [InlineData("&q=name")]
    [InlineData("&q=s")]
    public async Task PagesFollowTheCursorWithoutRepeatsOrGaps(string filter)
    {
        await using var app = await MigratedAsync();
        var user = await StaffAsync(app);
        foreach (var i in Enumerable.Range(1, 5))
        {
            await ProductAsync(app, $"S-{i}", name: filter == "&q=s" ? $"Same {i}" : null);
        }

        var first = await SearchAsync(app, user, $"?size=2{filter}");
        var second = await SearchAsync(app, user, $"?size=2{filter}&after={Next(first)}");
        var third = await SearchAsync(app, user, $"?size=2{filter}&after={Next(second)}");

        Assert.Equal(["S-1", "S-2"], Skus(first));
        Assert.Equal(["S-3", "S-4"], Skus(second));
        Assert.Equal(["S-5"], Skus(third));
        Assert.Null(Next(third));
    }

    [Fact]
    public async Task AFullLastPageHasNoCursorAndTheDefaultSizeIs10()
    {
        await using var app = await MigratedAsync();
        var user = await StaffAsync(app);
        foreach (var i in Enumerable.Range(1, 10))
        {
            await ProductAsync(app, $"S-{i:D2}");
        }

        Assert.Null(Next(await SearchAsync(app, user)));

        await ProductAsync(app, "S-11");
        var page = await SearchAsync(app, user);

        Assert.Equal(10, Skus(page).Count());
        Assert.NotNull(Next(page));
    }

    [Fact]
    public async Task EachTenantSearchesOnlyItsOwnProducts()
    {
        await using var app = await MigratedAsync();
        var user = await StaffAsync(app);
        await ProductAsync(app, "MUG-OURS");
        await ProductAsync(app, "MUG-THEIRS", tenant: "globex");

        Assert.Equal(["MUG-OURS"], Skus(await SearchAsync(app, user)));
        Assert.Equal(["MUG-OURS"], Skus(await SearchAsync(app, user, "?q=mug")));
    }

    [Theory]
    [InlineData("size", "0")]
    [InlineData("size", "101")]
    [InlineData("q", null)]
    public async Task BadParametersAreValidationErrors(string field, string? value)
    {
        await using var app = await MigratedAsync();
        var user = await StaffAsync(app);

        await AssertValidationAsync(await SendAsync(app, HttpMethod.Get, user, $"/products?{field}={value ?? new string('x', 201)}"), field);
    }

    [Fact]
    public async Task AMalformedCursorIs422()
    {
        await using var app = await MigratedAsync();
        var user = await StaffAsync(app);

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, user, "/products?after=not-a-cursor"), HttpStatusCode.UnprocessableEntity, "invalid-cursor");
    }

    [Theory]
    [InlineData(InventoryRoles.Viewer)]
    [InlineData(InventoryRoles.Operator)]
    [InlineData(InventoryRoles.Manager)]
    public async Task EveryInventoryRoleMaySearch(string role)
    {
        await using var app = await MigratedAsync();
        var user = await StaffAsync(app, role);
        await ProductAsync(app, "MUG-RED");

        Assert.Equal(["MUG-RED"], Skus(await SearchAsync(app, user)));
    }

    [Fact]
    public async Task ARenamedProductIsFoundByItsNewNameEvenWhenAnOlderEventArrivesLate()
    {
        await using var app = await MigratedAsync();
        var user = await StaffAsync(app);
        var product = await ProductAsync(app, "SKU-1", name: "Lamp");

        await app.InvokeAsync(Tenant, Event("updated", product, 3, "SKU-1", "Chair"));
        await app.InvokeAsync(Tenant, Event("updated", product, 2, "SKU-1", "Lampshade"));

        Assert.Empty(Skus(await SearchAsync(app, user, "?q=lamp")));
        var item = (await SearchAsync(app, user, "?q=chair")).GetProperty("items")[0];
        Assert.Equal("SKU-1|Chair", $"{item.GetProperty("sku")}|{item.GetProperty("name")}");
    }

    private static async Task<JsonElement> SearchAsync(InventoryApp app, Guid caller, string query = "")
    {
        var response = await SendAsync(app, HttpMethod.Get, caller, "/products" + query);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)}");
        return await JsonAsync(response);
    }

    private static IEnumerable<string> Skus(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("sku").GetString()!);

    private static string? Next(JsonElement page) => page.GetProperty("nextCursor").GetString();

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
