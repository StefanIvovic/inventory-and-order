using System.Net;
using System.Text.Json;
using static Order.Tests.GetCartTests;
using static Order.Tests.OrderApi;

namespace Order.Tests;

public sealed class CartCommandTests(ContainersFixture containers)
{
    [Fact]
    public async Task AddingANewProductCreatesTheCartWithItsCurrency()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var lamp = await ProductAsync(app, "Lamp", 12.5m, available: 10);

        var cart = await OkAsync(await AddAsync(app, customer, lamp, 2));

        Assert.Equal("EUR", cart.GetProperty("currency").GetString());
        Assert.Equal([$"{lamp}|SKU-1|Lamp|12.5|2|25|True"], Lines(cart));
        Assert.Equal(Lines(cart), Lines(await CartAsync(app, customer)));
    }

    [Fact]
    public async Task AddingAProductAgainGrowsItsLine()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);
        await OkAsync(await AddAsync(app, customer, lamp, 2));

        var cart = await OkAsync(await AddAsync(app, customer, lamp, 3));

        Assert.Equal([$"{lamp}|SKU-1|Lamp|10|5|50|True"], Lines(cart));
    }

    [Fact]
    public async Task SettingAQuantityReplacesItOrAddsTheLine()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);

        await OkAsync(await SetAsync(app, customer, lamp, 4));
        var cart = await OkAsync(await SetAsync(app, customer, lamp, 1));

        Assert.Equal([$"{lamp}|SKU-1|Lamp|10|1|10|True"], Lines(cart));
    }

    [Fact]
    public async Task RemovingTheLastLineClearsTheCurrencyAndAMissingLineIsANoOp()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);
        var desk = await ProductAsync(app, "Desk", 10m, available: 10);
        await OkAsync(await AddAsync(app, customer, lamp, 1));
        await OkAsync(await AddAsync(app, customer, desk, 1));

        var one = await OkAsync(await RemoveAsync(app, customer, lamp));
        var none = await OkAsync(await RemoveAsync(app, customer, desk));
        var again = await OkAsync(await RemoveAsync(app, customer, desk));

        Assert.Equal("EUR", one.GetProperty("currency").GetString());
        Assert.Single(one.GetProperty("lines").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, none.GetProperty("currency").ValueKind);
        Assert.Empty(none.GetProperty("lines").EnumerateArray());
        Assert.Empty(again.GetProperty("lines").EnumerateArray());
        Assert.Null(await app.ScalarAsync<string>("SELECT \"Currency\" FROM carts WHERE \"CustomerId\" = @customer", ("customer", customer)));
    }

    [Fact]
    public async Task AProductInAnotherCurrencyIsRefusedNamingTheCartsCurrency()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        await OkAsync(await AddAsync(app, customer, await ProductAsync(app, "Lamp", 10m, available: 10), 1));
        var dollars = await ProductAsync(app, "Desk", 10m, available: 10, currency: "USD");

        var added = await AddAsync(app, customer, dollars, 1);
        var set = await SetAsync(app, customer, dollars, 1);

        await AssertProblemAsync(added, HttpStatusCode.UnprocessableEntity, "cart-currency");
        await AssertProblemAsync(set, HttpStatusCode.UnprocessableEntity, "cart-currency");
        Assert.Contains("EUR", (await JsonAsync(added)).GetProperty("detail").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MoreThanIsAvailableIsRefusedWithTheAvailableQuantity()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 5);
        await OkAsync(await AddAsync(app, customer, lamp, 3));

        var added = await AddAsync(app, customer, lamp, 3);
        var set = await SetAsync(app, customer, lamp, 6);

        await AssertProblemAsync(added, HttpStatusCode.UnprocessableEntity, "not-enough-stock");
        await AssertProblemAsync(set, HttpStatusCode.UnprocessableEntity, "not-enough-stock");
        Assert.Equal(5, (await JsonAsync(added)).GetProperty("available").GetInt64());
        Assert.Equal([$"{lamp}|SKU-1|Lamp|10|3|30|True"], Lines(await CartAsync(app, customer)));
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("archived")]
    [InlineData("stock-only")]
    public async Task AProductOrderCannotSellIsNotFound(string kind)
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        if (kind == "archived")
        {
            await app.InvokeAsync(Tenant, ProductCopyEventTests.Event("archived", product, 1, "Lamp"));
        }
        else if (kind == "stock-only")
        {
            await app.InvokeAsync(Tenant, ProductCopyEventTests.Availability(product, 5, 1));
        }

        await AssertProblemAsync(await AddAsync(app, Guid.NewGuid(), product, 1), HttpStatusCode.NotFound, "not-found");
        await AssertProblemAsync(await SetAsync(app, Guid.NewGuid(), product, 1), HttpStatusCode.NotFound, "not-found");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1000)]
    [InlineData(1.5)]
    public async Task AQuantityMustBeAWholeNumberFrom1To999(decimal quantity)
    {
        await using var app = await MigratedAsync();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 2000);

        await AssertValidationAsync(await AddAsync(app, Guid.NewGuid(), lamp, quantity), "quantity");
        await AssertValidationAsync(await SetAsync(app, Guid.NewGuid(), lamp, quantity), "quantity");
    }

    [Fact]
    public async Task AddingPast999IsAValidationError()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 2000);
        await OkAsync(await AddAsync(app, customer, lamp, 600));

        await AssertValidationAsync(await AddAsync(app, customer, lamp, 400), "quantity");
    }

    [Fact]
    public async Task ConcurrentAddsInTwoCurrenciesLeaveOneCurrency()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var euros = await ProductAsync(app, "Lamp", 10m, available: 10);
        var dollars = await ProductAsync(app, "Desk", 10m, available: 10, currency: "USD");

        var answers = await Task.WhenAll(AddAsync(app, customer, euros, 1), AddAsync(app, customer, dollars, 1));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity],
            answers.Select(a => a.StatusCode).Order());
        var cart = await CartAsync(app, customer);
        Assert.Single(cart.GetProperty("lines").EnumerateArray());
        Assert.True(cart.GetProperty("actions").GetProperty("canPlaceOrder").GetBoolean());
    }

    [Fact]
    public async Task StaffAreRefused()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Post, manager, "/cart/lines", new { productId = lamp, quantity = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Put, manager, $"/cart/lines/{lamp}", new { quantity = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Delete, manager, $"/cart/lines/{lamp}")).StatusCode);
    }

    private static Task<HttpResponseMessage> AddAsync(OrderApp app, Guid customer, Guid product, decimal quantity) =>
        SendAsCustomerAsync(app, HttpMethod.Post, customer, "/cart/lines", new { productId = product, quantity });

    private static Task<HttpResponseMessage> SetAsync(OrderApp app, Guid customer, Guid product, decimal quantity) =>
        SendAsCustomerAsync(app, HttpMethod.Put, customer, $"/cart/lines/{product}", new { quantity });

    private static Task<HttpResponseMessage> RemoveAsync(OrderApp app, Guid customer, Guid product) =>
        SendAsCustomerAsync(app, HttpMethod.Delete, customer, $"/cart/lines/{product}");

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
