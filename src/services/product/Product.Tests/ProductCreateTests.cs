using System.Net;
using static Product.Tests.CatalogApi;

namespace Product.Tests;

public sealed class ProductCreateTests(ContainersFixture containers)
{
    [Fact]
    public async Task AProductWithoutACurrencyIsPricedInTheTenantsDefault()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        var response = await SendAsync(app, HttpMethod.Post, admin, "/products", new { sku = "Shirt-1", name = " Red shirt ", description = " Cotton ", price = 19.9m });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await JsonAsync(response)).GetProperty("id").GetGuid();
        Assert.Equal($"/products/{id}", response.Headers.Location?.OriginalString);
        var detail = await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, $"/products/{id}"));
        Assert.Equal("Shirt-1|Red shirt|Cotton|19.9|EUR|active", $"{detail.GetProperty("sku")}|{detail.GetProperty("name")}|{detail.GetProperty("description")}|{detail.GetProperty("price")}|{detail.GetProperty("currency")}|{detail.GetProperty("status")}");
    }

    [Fact]
    public async Task AProductCanBePricedInAnotherOfTheTenantsCurrencies()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        var id = await CreateAsync(app, admin, "A", 5m, "USD");

        Assert.Equal("USD", (await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, $"/products/{id}"))).GetProperty("currency").GetString());
    }

    public static TheoryData<string, object> Invalid => new()
    {
        { "sku", new { sku = "", name = "N", price = 1m } },
        { "sku", new { sku = "has space", name = "N", price = 1m } },
        { "sku", new { sku = new string('A', 65), name = "N", price = 1m } },
        { "name", new { sku = "A", name = "  ", price = 1m } },
        { "name", new { sku = "A", name = new string('n', 201), price = 1m } },
        { "description", new { sku = "A", name = "N", description = new string('d', 2001), price = 1m } },
        { "price", new { sku = "A", name = "N", price = -1m } },
        { "price", new { sku = "A", name = "N", price = 1.234m } },
        { "price", new { sku = "A", name = "N", price = 1_000_000_000_000_000m } },
        { "currency", new { sku = "A", name = "N", price = 1m, currency = "GBP" } },
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public async Task InvalidFieldsAreValidationErrors(string field, object body)
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        await AssertValidationAsync(await SendAsync(app, HttpMethod.Post, admin, "/products", body), field);
        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM products"));
    }

    [Fact]
    public async Task ThePriceMayNotHaveMoreDecimalsThanItsCurrency()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        await CatalogData.AddCurrencyAsync(app, Tenant, "JPY", "Japanese yen", 0);

        await AssertValidationAsync(await SendAsync(app, HttpMethod.Post, admin, "/products", new { sku = "A", name = "N", price = 10.5m, currency = "JPY" }), "price");
        await CreateAsync(app, admin, "B", 10.0m, "JPY");
        await CreateAsync(app, admin, "C", 10.50m, "EUR");
    }

    [Fact]
    public async Task ASkuIsUniquePerTenantIgnoringCase()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var other = await AdminAsync(app, "globex");
        await CreateAsync(app, admin, "Shirt-1");

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Post, admin, "/products", new { sku = "SHIRT-1", name = "N", price = 1m }), HttpStatusCode.Conflict, "product-sku-taken");
        await CreateAsync(app, other, "SHIRT-1", tenant: "globex");
    }

    [Fact]
    public async Task TwoConcurrentCreatesWithTheSameSkuGiveOneProduct()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            SendAsync(app, HttpMethod.Post, admin, "/products", new { sku = "RACE", name = "N", price = 1m })));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
        await AssertProblemAsync(responses.Single(r => r.StatusCode == HttpStatusCode.Conflict), HttpStatusCode.Conflict, "product-sku-taken");
        Assert.Equal(1L, await app.ScalarAsync<long>("SELECT count(*) FROM products"));
    }

    [Fact]
    public async Task RemovingACurrencyRacedAgainstACreateNeverLetsBothSucceed()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        for (var round = 0; round < 5; round++)
        {
            var code = $"X{(char)('A' + round)}Z";
            await CatalogData.AddCurrencyAsync(app, Tenant, code);

            var remove = SendAsync(app, HttpMethod.Delete, admin, $"/currencies/{code}");
            var create = SendAsync(app, HttpMethod.Post, admin, "/products", new { sku = $"R{round}", name = "N", price = 1m, currency = code });
            var (removed, created) = (await remove, await create);

            Assert.False(removed.StatusCode == HttpStatusCode.NoContent && created.StatusCode == HttpStatusCode.Created, $"round {round}: both succeeded");
            if (removed.StatusCode != HttpStatusCode.NoContent)
            {
                await AssertProblemAsync(removed, HttpStatusCode.Conflict, "currency-in-use");
            }

            if (created.StatusCode != HttpStatusCode.Created && created.StatusCode != HttpStatusCode.BadRequest)
            {
                await AssertProblemAsync(created, HttpStatusCode.Conflict, "currency-unavailable");
            }
        }
    }

    [Fact]
    public async Task AViewerCannotCreateAndAnotherTenantsProductIsNotFound()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var viewer = await ViewerAsync(app);
        var other = await AdminAsync(app, "globex");
        var id = await CreateAsync(app, other, "G", tenant: "globex");

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Post, viewer, "/products", new { sku = "V", name = "N", price = 1m })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(app, HttpMethod.Get, admin, $"/products/{id}")).StatusCode);
    }

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
