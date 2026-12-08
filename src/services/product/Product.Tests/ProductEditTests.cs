using System.Net;
using System.Text.Json;
using static Product.Tests.CatalogApi;

namespace Product.Tests;

public sealed class ProductEditTests(ContainersFixture containers)
{
    [Fact]
    public async Task AnEditChangesNameDescriptionPriceAndCurrencyButNeverTheSku()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var id = await CreateAsync(app, admin, "Shirt-1", 10m);

        var response = await SendAsync(app, HttpMethod.Put, admin, $"/products/{id}", new { name = "Blue shirt", description = "Linen", price = 12.5m, currency = "USD", sku = "Shirt-1" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await DetailAsync(app, admin, id);
        Assert.Equal("Shirt-1|Blue shirt|Linen|12.5|USD", $"{detail.GetProperty("sku")}|{detail.GetProperty("name")}|{detail.GetProperty("description")}|{detail.GetProperty("price")}|{detail.GetProperty("currency")}");
    }

    [Fact]
    public async Task ChangingTheSkuIsRefused()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var id = await CreateAsync(app, admin, "Shirt-1");

        await AssertProblemAsync(
            await SendAsync(app, HttpMethod.Put, admin, $"/products/{id}", new { name = "N", price = 1m, currency = "EUR", sku = "SHIRT-1" }),
            HttpStatusCode.UnprocessableEntity,
            "sku-immutable");
        Assert.Equal("Shirt-1", (await DetailAsync(app, admin, id)).GetProperty("sku").GetString());
    }

    [Fact]
    public async Task AnEditIsValidatedLikeACreate()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        await CatalogData.AddCurrencyAsync(app, Tenant, "JPY", "Japanese yen", 0);
        var id = await CreateAsync(app, admin, "A");

        await AssertValidationAsync(await SendAsync(app, HttpMethod.Put, admin, $"/products/{id}", new { name = "", price = 1m, currency = "EUR" }), "name");
        await AssertValidationAsync(await SendAsync(app, HttpMethod.Put, admin, $"/products/{id}", new { name = "N", price = 1m, currency = "GBP" }), "currency");
        await AssertValidationAsync(await SendAsync(app, HttpMethod.Put, admin, $"/products/{id}", new { name = "N", price = 1.5m, currency = "JPY" }), "price");
    }

    [Fact]
    public async Task ArchiveAndRestoreAreIdempotentAndAnArchivedProductCannotBeEdited()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var id = await CreateAsync(app, admin, "A");

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Post, admin, $"/products/{id}/archive")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Post, admin, $"/products/{id}/archive")).StatusCode);
        var archived = await DetailAsync(app, admin, id);
        Assert.Equal("archived|False|False|True", Flags(archived));
        await AssertProblemAsync(
            await SendAsync(app, HttpMethod.Put, admin, $"/products/{id}", new { name = "N", price = 1m, currency = "EUR" }),
            HttpStatusCode.Conflict,
            "product-archived");

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Post, admin, $"/products/{id}/restore")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Post, admin, $"/products/{id}/restore")).StatusCode);
        Assert.Equal("active|True|True|False", Flags(await DetailAsync(app, admin, id)));
    }

    [Fact]
    public async Task AViewerCannotChangeProductsAndAnotherTenantsProductIsNotFound()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var viewer = await ViewerAsync(app);
        var id = await CreateAsync(app, admin, "A");
        var other = await AdminAsync(app, "globex");
        var theirs = await CreateAsync(app, other, "G", tenant: "globex");

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Put, viewer, $"/products/{id}", new { name = "N", price = 1m, currency = "EUR" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Post, viewer, $"/products/{id}/archive")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Post, viewer, $"/products/{id}/restore")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(app, HttpMethod.Put, admin, $"/products/{theirs}", new { name = "N", price = 1m, currency = "EUR" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(app, HttpMethod.Post, admin, $"/products/{theirs}/archive")).StatusCode);
    }

    [Fact]
    public async Task EachChangeAddsOneToTheVersionAndNoOpsDoNot()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var id = await CreateAsync(app, admin, "A", 10m);
        var versions = new List<long> { await VersionAsync(app, id) };
        var edit = new { name = "Renamed", price = 10m, currency = "EUR" };

        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Put, $"/products/{id}", edit),
            (HttpMethod.Put, $"/products/{id}", edit),
            (HttpMethod.Post, $"/products/{id}/archive", null),
            (HttpMethod.Post, $"/products/{id}/archive", null),
            (HttpMethod.Put, $"/products/{id}", new { name = "Again", price = 10m, currency = "EUR" }),
            (HttpMethod.Post, $"/products/{id}/restore", null),
            (HttpMethod.Post, $"/products/{id}/restore", null),
        })
        {
            await SendAsync(app, method, admin, path, body);
            versions.Add(await VersionAsync(app, id));
        }

        Assert.Equal([1L, 2L, 2L, 3L, 3L, 3L, 4L, 4L], versions);
    }

    private static async Task<long> VersionAsync(ProductApp app, Guid id) =>
        await app.ScalarAsync<long>("SELECT \"Version\" FROM products WHERE \"Id\" = @id", ("id", id));

    private static string Flags(JsonElement detail)
    {
        var actions = detail.GetProperty("actions");
        return $"{detail.GetProperty("status")}|{actions.GetProperty("canEdit").GetBoolean()}|{actions.GetProperty("canArchive").GetBoolean()}|{actions.GetProperty("canRestore").GetBoolean()}";
    }

    private static async Task<JsonElement> DetailAsync(ProductApp app, Guid caller, Guid id) =>
        await JsonAsync(await SendAsync(app, HttpMethod.Get, caller, $"/products/{id}"));

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
