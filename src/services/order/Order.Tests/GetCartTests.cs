using System.Net;
using System.Text.Json;
using static Order.Tests.OrderApi;

namespace Order.Tests;

public sealed class GetCartTests(ContainersFixture containers)
{
    [Fact]
    public async Task ACustomerWithoutACartSeesAnEmptyOne()
    {
        await using var app = await MigratedAsync();

        var cart = await CartAsync(app, Guid.NewGuid());

        Assert.Equal(JsonValueKind.Null, cart.GetProperty("currency").ValueKind);
        Assert.Empty(cart.GetProperty("lines").EnumerateArray());
        Assert.Equal(0, cart.GetProperty("units").GetInt32());
        Assert.Equal(0m, cart.GetProperty("total").GetDecimal());
        Assert.False(cart.GetProperty("actions").GetProperty("canPlaceOrder").GetBoolean());
    }

    [Fact]
    public async Task LinesShowTheCurrentNameAndPriceInTheOrderTheyWereAdded()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var lamp = await ProductAsync(app, "Lamp", 12.5m, available: 10);
        var desk = await ProductAsync(app, "Desk", 100m, available: 10);
        await CartLinesAsync(app, customer, "EUR", (desk, 1), (lamp, 3));
        await app.InvokeAsync(Tenant, ProductCopyEventTests.Event("updated", lamp, 2, "Blue lamp", 12.75m));

        var cart = await CartAsync(app, customer);

        Assert.Equal("EUR", cart.GetProperty("currency").GetString());
        Assert.Equal(
            [$"{desk}|SKU-1|Desk|100|1|100|True", $"{lamp}|SKU-1|Blue lamp|12.75|3|38.25|True"],
            Lines(cart));
        Assert.Equal(4, cart.GetProperty("units").GetInt32());
        Assert.Equal(138.25m, cart.GetProperty("total").GetDecimal());
        Assert.True(cart.GetProperty("actions").GetProperty("canPlaceOrder").GetBoolean());
    }

    [Theory]
    [InlineData("archived")]
    [InlineData("short")]
    [InlineData("currency")]
    public async Task ALineThatCannotBeOrderedIsUnavailableAndBlocksPlacing(string reason)
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);
        var desk = await ProductAsync(app, "Desk", 10m, available: 10);
        await CartLinesAsync(app, customer, "EUR", (lamp, 1), (desk, 3));
        await app.InvokeAsync(Tenant, reason switch
        {
            "archived" => ProductCopyEventTests.Event("archived", desk, 2, "Desk", 10m),
            "short" => ProductCopyEventTests.Availability(desk, 2, 2),
            _ => ProductCopyEventTests.Event("updated", desk, 2, "Desk", 10m, "USD"),
        });

        var cart = await CartAsync(app, customer);

        Assert.Equal(["True", "False"], Lines(cart).Select(line => line.Split('|')[^1]));
        Assert.False(cart.GetProperty("actions").GetProperty("canPlaceOrder").GetBoolean());
    }

    [Fact]
    public async Task ACustomerSeesOnlyTheirOwnCart()
    {
        await using var app = await MigratedAsync();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);
        var other = Guid.NewGuid();
        await CartLinesAsync(app, other, "EUR", (lamp, 2));

        var mine = await CartAsync(app, Guid.NewGuid());
        var theirs = await CartAsync(app, other);

        Assert.Empty(mine.GetProperty("lines").EnumerateArray());
        Assert.Single(theirs.GetProperty("lines").EnumerateArray());
    }

    [Fact]
    public async Task TheSameCustomerIdInAnotherShopHasAnotherCart()
    {
        await using var app = await MigratedAsync();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);
        var customer = Guid.NewGuid();
        await CartLinesAsync(app, customer, "EUR", (lamp, 2));

        var response = await SendAsCustomerAsync(app, HttpMethod.Get, customer, "/cart", tenant: "globex");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await JsonAsync(response)).GetProperty("lines").EnumerateArray());
    }

    [Fact]
    public async Task StaffAreRefused()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);

        var response = await SendAsync(app, HttpMethod.Get, manager, "/cart");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    internal static async Task<Guid> ProductAsync(OrderApp app, string name, decimal price, long available, string currency = "EUR")
    {
        var product = Guid.NewGuid();
        await app.InvokeAsync(Tenant, ProductCopyEventTests.Event("created", product, 1, name, price, currency));
        await app.InvokeAsync(Tenant, ProductCopyEventTests.Availability(product, available, 1));
        return product;
    }

    internal static async Task CartLinesAsync(OrderApp app, Guid customer, string currency, params (Guid Product, int Quantity)[] lines)
    {
        await app.ExecuteAsync(
            "INSERT INTO carts (\"TenantId\", \"CustomerId\", \"Currency\", \"UpdatedAt\") VALUES (@tenant, @customer, @currency, now())",
            ("tenant", Tenant), ("customer", customer), ("currency", currency));
        var added = new DateTimeOffset(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);
        foreach (var (product, quantity) in lines)
        {
            added = added.AddMinutes(1);
            await app.ExecuteAsync(
                "INSERT INTO cart_lines (\"TenantId\", \"CustomerId\", \"ProductId\", \"Quantity\", \"AddedAt\") VALUES (@tenant, @customer, @product, @quantity, @added)",
                ("tenant", Tenant), ("customer", customer), ("product", product), ("quantity", quantity), ("added", added));
        }
    }

    internal static async Task<JsonElement> CartAsync(OrderApp app, Guid customer)
    {
        var response = await SendAsCustomerAsync(app, HttpMethod.Get, customer, "/cart");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await JsonAsync(response);
    }

    internal static List<string> Lines(JsonElement cart) =>
    [
        .. cart.GetProperty("lines").EnumerateArray().Select(line =>
            $"{line.GetProperty("productId").GetGuid()}|{line.GetProperty("sku").GetString()}|{line.GetProperty("name").GetString()}|{line.GetProperty("unitPrice").GetDecimal():0.####}|{line.GetProperty("quantity").GetInt32()}|{line.GetProperty("lineTotal").GetDecimal():0.####}|{line.GetProperty("available").GetBoolean()}"),
    ];

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
