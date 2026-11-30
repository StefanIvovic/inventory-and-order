using System.Net;
using System.Text.Json;
using static Product.Tests.CatalogApi;

namespace Product.Tests;

public sealed class ProductListTests(ContainersFixture containers)
{
    [Fact]
    public async Task PagesFollowSkuOrderWithACursorAndAnOptionalTotal()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        foreach (var sku in Enumerable.Range(1, 23).Select(i => $"p-{i:D2}"))
        {
            await CatalogData.InsertProductAsync(app, Tenant, sku, "EUR", 1m);
        }

        var first = await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, "/products?size=10&includeTotal=true"));
        var second = await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, $"/products?size=10&after={first.GetProperty("nextCursor").GetString()}"));
        var third = await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, $"/products?size=10&after={second.GetProperty("nextCursor").GetString()}"));

        Assert.Equal(23, first.GetProperty("total").GetInt32());
        Assert.False(second.TryGetProperty("total", out _));
        Assert.Equal(Enumerable.Range(1, 23).Select(i => $"p-{i:D2}"), Skus(first).Concat(Skus(second)).Concat(Skus(third)));
        Assert.Equal(JsonValueKind.Null, third.GetProperty("nextCursor").ValueKind);
    }

    [Theory]
    [InlineData("?size=0")]
    [InlineData("?size=101")]
    [InlineData("?status=deleted")]
    public async Task BadParametersAreValidationErrors(string query)
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(app, HttpMethod.Get, admin, "/products" + query)).StatusCode);
    }

    [Fact]
    public async Task AMalformedCursorIs422()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, admin, "/products?after=not-a-cursor"), HttpStatusCode.UnprocessableEntity, "invalid-cursor");
    }

    [Theory]
    [InlineData("shi", new[] { "SHIRT-1", "shirt-2" })]
    [InlineData("SHIRT-1", new[] { "SHIRT-1" })]
    [InlineData("blue", new[] { "cap-1" })]
    [InlineData("%", new[] { "%pct" })]
    [InlineData("u_", new string[0])]
    public async Task SearchMatchesSkuOrNamePrefixIgnoringCase(string q, string[] expected)
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        await CreateAsync(app, admin, "SHIRT-1", name: "Red shirt");
        await CreateAsync(app, admin, "shirt-2", name: "Green shirt");
        await CreateAsync(app, admin, "cap-1", name: "Blue cap");
        await CatalogData.InsertProductAsync(app, Tenant, "%pct", "EUR", 1m);
        await CreateAsync(app, admin, "ux1", name: "Plain");

        var page = await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, $"/products?q={Uri.EscapeDataString(q)}"));

        Assert.Equal(expected.Order(StringComparer.Ordinal), Skus(page).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task TheStatusFilterDefaultsToActive()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        await CreateAsync(app, admin, "A");
        var archived = await CreateAsync(app, admin, "B");
        await CatalogData.ArchiveAsync(app, archived);

        Assert.Equal(["A"], Skus(await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, "/products"))));
        Assert.Equal(["B"], Skus(await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, "/products?status=archived"))));
        Assert.Equal(["A", "B"], Skus(await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, "/products?status=all"))));
    }

    [Fact]
    public async Task FlagsFollowPermissionsAndStatus()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var viewer = await ViewerAsync(app);
        await CreateAsync(app, admin, "A", 2.5m, "USD");
        var archived = await CreateAsync(app, admin, "B");
        await CatalogData.ArchiveAsync(app, archived);

        var asAdmin = await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, "/products?status=all"));
        var asViewer = await JsonAsync(await SendAsync(app, HttpMethod.Get, viewer, "/products?status=all"));

        Assert.True(asAdmin.GetProperty("actions").GetProperty("canCreate").GetBoolean());
        Assert.Equal(["A|2.5|USD|active|True|True|False", "B|10|EUR|archived|False|False|True"], Rows(asAdmin));
        Assert.False(asViewer.GetProperty("actions").GetProperty("canCreate").GetBoolean());
        Assert.Equal(["A|2.5|USD|active|False|False|False", "B|10|EUR|archived|False|False|False"], Rows(asViewer));
    }

    [Fact]
    public async Task ACallerWithoutTheViewPermissionIs403()
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);
        var nobody = Guid.NewGuid();
        await app.AddLocalUserAsync(Tenant, nobody);

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Get, nobody, "/products")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Get, nobody, $"/products/{Guid.NewGuid()}")).StatusCode);
    }

    public static IEnumerable<string> Skus(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("sku").GetString()!);

    private static IEnumerable<string> Rows(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i =>
        {
            var actions = i.GetProperty("actions");
            return $"{i.GetProperty("sku")}|{i.GetProperty("price")}|{i.GetProperty("currency")}|{i.GetProperty("status")}|{actions.GetProperty("canEdit").GetBoolean()}|{actions.GetProperty("canArchive").GetBoolean()}|{actions.GetProperty("canRestore").GetBoolean()}";
        });

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
