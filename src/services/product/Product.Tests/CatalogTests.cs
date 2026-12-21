using System.Net;
using System.Text.Json;
using static Product.Tests.CatalogApi;

namespace Product.Tests;

public sealed class CatalogTests(ContainersFixture containers)
{
    [Fact]
    public async Task TheListHasOnlyActiveProductsOfTheTenantInSkuOrder()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var otherAdmin = await AdminAsync(app, "globex");
        await CreateAsync(app, admin, "b-2", 2.5m, "USD", "Mug");
        await CreateAsync(app, admin, "A-1", 19.9m, name: "Red T-shirt");
        var archived = await CreateAsync(app, admin, "c-3");
        await CatalogData.ArchiveAsync(app, archived);
        await CreateAsync(app, otherAdmin, "a-0", tenant: "globex");
        await CatalogData.StockAllAsync(app);

        var page = await JsonAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), "/catalog/products?includeTotal=true"));

        Assert.Equal(["A-1|Red T-shirt|19.9|EUR", "b-2|Mug|2.5|USD"], Rows(page));
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Equal(JsonValueKind.Null, page.GetProperty("nextCursor").ValueKind);
        Assert.Equal(["currency", "id", "name", "price", "sku"], page.GetProperty("items")[0].EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(["items", "nextCursor", "total"], page.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task PagesFollowSkuOrderWithACursorAndTheTotalOnlyWhenAsked()
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);
        foreach (var sku in Enumerable.Range(1, 12).Select(i => $"p-{i:D2}"))
        {
            await CatalogData.InsertProductAsync(app, Tenant, sku, "EUR", 1m);
        }
        await CatalogData.StockAllAsync(app);

        var customer = Guid.NewGuid();
        var first = await JsonAsync(await SendAsCustomerAsync(app, HttpMethod.Get, customer, "/catalog/products?size=10&includeTotal=true"));
        var second = await JsonAsync(await SendAsCustomerAsync(app, HttpMethod.Get, customer, $"/catalog/products?size=10&after={first.GetProperty("nextCursor").GetString()}"));

        Assert.Equal(12, first.GetProperty("total").GetInt32());
        Assert.False(second.TryGetProperty("total", out _));
        Assert.Equal(Enumerable.Range(1, 12).Select(i => $"p-{i:D2}"), Skus(first).Concat(Skus(second)));
        Assert.Equal(JsonValueKind.Null, second.GetProperty("nextCursor").ValueKind);
    }

    [Fact]
    public async Task TheDefaultPageHas25Products()
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);
        foreach (var sku in Enumerable.Range(1, 26).Select(i => $"p-{i:D2}"))
        {
            await CatalogData.InsertProductAsync(app, Tenant, sku, "EUR", 1m);
        }
        await CatalogData.StockAllAsync(app);

        var page = await JsonAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), "/catalog/products"));

        Assert.Equal(25, Skus(page).Count());
        Assert.False(page.TryGetProperty("total", out _));
    }

    [Theory]
    [InlineData("shi", new[] { "SHIRT-1", "shirt-2" })]
    [InlineData("blue", new[] { "cap-1" })]
    [InlineData("old", new string[0])]
    public async Task SearchMatchesSkuOrNamePrefixIgnoringCaseAmongActiveProducts(string q, string[] expected)
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        await CreateAsync(app, admin, "SHIRT-1", name: "Red shirt");
        await CreateAsync(app, admin, "shirt-2", name: "Green shirt");
        await CreateAsync(app, admin, "cap-1", name: "Blue cap");
        var old = await CreateAsync(app, admin, "old-1", name: "Old cap");
        await CatalogData.ArchiveAsync(app, old);
        await CatalogData.StockAllAsync(app);

        var page = await JsonAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), $"/catalog/products?q={Uri.EscapeDataString(q)}"));

        Assert.Equal(expected.Order(StringComparer.Ordinal), Skus(page).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("?size=0")]
    [InlineData("?size=101")]
    public async Task ASizeOutsideTheRangeIsAValidationError(string query)
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);

        await AssertValidationAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), "/catalog/products" + query), "size");
    }

    [Fact]
    public async Task AMalformedCursorIs422()
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);

        await AssertProblemAsync(
            await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), "/catalog/products?after=not-a-cursor"),
            HttpStatusCode.UnprocessableEntity,
            "invalid-cursor");
    }

    [Fact]
    public async Task TheDetailHasTheDescriptionAndNoStaffFields()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var created = await SendAsync(app, HttpMethod.Post, admin, "/products", new { sku = "MUG", name = "Mug", description = "Big\nmug", price = 7.50m, currency = "USD" });
        var id = (await JsonAsync(created)).GetProperty("id").GetGuid();
        await CatalogData.StockAllAsync(app);

        var detail = await JsonAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), $"/catalog/products/{id}"));

        Assert.Equal(["currency", "description", "id", "name", "price", "sku"], detail.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(id, detail.GetProperty("id").GetGuid());
        Assert.Equal("MUG|Mug|7.5|USD|Big\nmug", $"{detail.GetProperty("sku")}|{detail.GetProperty("name")}|{detail.GetProperty("price")}|{detail.GetProperty("currency")}|{detail.GetProperty("description")}");
    }

    [Fact]
    public async Task ADetailWithoutADescriptionHasNull()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var id = await CreateAsync(app, admin, "CAP");
        await CatalogData.StockAllAsync(app);

        var detail = await JsonAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), $"/catalog/products/{id}"));

        Assert.Equal(JsonValueKind.Null, detail.GetProperty("description").ValueKind);
    }

    [Fact]
    public async Task ArchivedUnknownAndOtherTenantsProductsAreNotFound()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var otherAdmin = await AdminAsync(app, "globex");
        var archived = await CreateAsync(app, admin, "OLD");
        await CatalogData.ArchiveAsync(app, archived);
        var foreign = await CreateAsync(app, otherAdmin, "THEIRS", tenant: "globex");
        var customer = Guid.NewGuid();
        await CatalogData.StockAllAsync(app);

        foreach (var id in new[] { archived, foreign, Guid.NewGuid() })
        {
            await AssertProblemAsync(await SendAsCustomerAsync(app, HttpMethod.Get, customer, $"/catalog/products/{id}"), HttpStatusCode.NotFound, "not-found");
        }
    }

    [Fact]
    public async Task StaffWithoutRolesAreRefusedAndCallsWithoutATokenAre401()
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);
        var nobody = Guid.NewGuid();
        await app.AddLocalUserAsync(Tenant, nobody);

        foreach (var path in new[] { "/catalog/products", $"/catalog/products/{Guid.NewGuid()}" })
        {
            await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, nobody, path), HttpStatusCode.Forbidden, "permission-denied");
            Assert.Equal(HttpStatusCode.Unauthorized, (await SendWithTokenAsync(app, HttpMethod.Get, null, path)).StatusCode);
        }
    }

    [Fact]
    public async Task StaffSeeTheSameCatalogAsCustomers()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var viewer = await ViewerAsync(app);
        await CreateAsync(app, admin, "A");
        var archived = await CreateAsync(app, admin, "B");
        await CatalogData.ArchiveAsync(app, archived);
        await CatalogData.StockAllAsync(app);

        var asViewer = await JsonAsync(await SendAsync(app, HttpMethod.Get, viewer, "/catalog/products"));
        var asCustomer = await JsonAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), "/catalog/products"));

        Assert.Equal(Rows(asCustomer), Rows(asViewer));
        Assert.Equal(["A"], Skus(asViewer));
    }

    [Fact]
    public async Task ProductsWithNothingAvailableAreNeitherListedNorCounted()
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);
        foreach (var sku in new[] { "cap-1", "cap-2", "cap-3" })
        {
            await CatalogData.InsertProductAsync(app, Tenant, sku, "EUR", 1m);
        }

        await app.ExecuteAsync("UPDATE products SET \"Available\" = 4, \"StockVersion\" = 2 WHERE \"Sku\" = 'cap-2'");

        var page = await JsonAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), "/catalog/products?includeTotal=true"));
        var search = await JsonAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), "/catalog/products?q=cap&includeTotal=true"));

        Assert.Equal(["cap-2"], Skus(page));
        Assert.Equal(1, page.GetProperty("total").GetInt32());
        Assert.Equal(["cap-2"], Skus(search));
        Assert.Equal(1, search.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task TheDetailOfAProductWithNothingAvailableIsNotFound()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var id = await CreateAsync(app, admin, "CAP");

        await AssertProblemAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), $"/catalog/products/{id}"), HttpStatusCode.NotFound, "not-found");
    }

    [Fact]
    public async Task TheStaffListStillHasProductsWithNothingAvailable()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var id = await CreateAsync(app, admin, "CAP");

        var list = await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, "/products"));
        var detail = await SendAsync(app, HttpMethod.Get, admin, $"/products/{id}");

        Assert.Equal(["CAP"], Skus(list));
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
    }

    private static IEnumerable<string> Skus(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("sku").GetString()!);

    private static IEnumerable<string> Rows(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => $"{i.GetProperty("sku")}|{i.GetProperty("name")}|{i.GetProperty("price")}|{i.GetProperty("currency")}");

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
