using System.Net;
using System.Text.Json;
using Order.Api.Ordering;
using static Order.Tests.OrderApi;

namespace Order.Tests;

public sealed class MyOrdersTests(ContainersFixture containers)
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ACustomerSeesOnlyTheirOrdersNewestFirst()
    {
        await using var app = await MigratedAsync();
        var me = Guid.NewGuid();
        await OrderAsync(app, me, 1001, Start, 2);
        await OrderAsync(app, Guid.NewGuid(), 1002, Start.AddHours(1), 1);
        await OrderAsync(app, me, 1003, Start.AddHours(2), 3, OrderStatuses.ConfirmedValue.Id);
        await OrderAsync(app, me, 1004, Start.AddHours(2), 1, tenant: "globex");

        var page = await ListAsync(app, me, "");

        Assert.Equal(["1003|confirmed|3|30|EUR", "1001|waiting-for-stock|2|20|EUR"], Items(page));
        Assert.Equal(JsonValueKind.Null, page.GetProperty("nextCursor").ValueKind);
    }

    [Fact]
    public async Task PagesFollowTheCursorAndCanCarryTheTotal()
    {
        await using var app = await MigratedAsync();
        var me = Guid.NewGuid();
        for (var i = 0; i < 5; i++)
        {
            await OrderAsync(app, me, 1001 + i, i < 2 ? Start : Start.AddHours(i), 1);
        }

        var seen = new List<string>();
        var first = await ListAsync(app, me, "?size=2&includeTotal=true");
        Assert.Equal(5, first.GetProperty("total").GetInt32());
        var page = first;
        while (true)
        {
            seen.AddRange(Items(page).Select(i => i.Split('|')[0]));
            if (page.GetProperty("nextCursor").ValueKind == JsonValueKind.Null)
            {
                break;
            }

            page = await ListAsync(app, me, $"?size=2&after={page.GetProperty("nextCursor").GetString()}");
        }

        Assert.Equal(5, seen.Count);
        Assert.Equal(["1005", "1004", "1003"], seen.Take(3));
        Assert.Equal(["1001", "1002"], seen.Skip(3).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task AnInvalidCursorIsRefused()
    {
        await using var app = await MigratedAsync();

        await AssertProblemAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), "/my/orders?after=nonsense"), HttpStatusCode.UnprocessableEntity, "invalid-cursor");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task APageSizeIsFrom1To100(int size)
    {
        await using var app = await MigratedAsync();

        await AssertValidationAsync(await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), $"/my/orders?size={size}"), "size");
    }

    [Fact]
    public async Task ACustomerOpensTheirOrderButNotAnotherCustomers()
    {
        await using var app = await MigratedAsync();
        var me = Guid.NewGuid();
        var mine = await OrderAsync(app, me, 1001, Start, 2);
        var theirs = await OrderAsync(app, Guid.NewGuid(), 1002, Start, 1);

        var response = await SendAsCustomerAsync(app, HttpMethod.Get, me, $"/my/orders/{mine}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = await JsonAsync(response);
        Assert.Equal(1001, order.GetProperty("number").GetInt64());
        Assert.Equal("waiting-for-stock", order.GetProperty("status").GetString());
        Assert.False(order.TryGetProperty("customerEmail", out _));
        Assert.False(order.GetProperty("actions").GetProperty("canCancel").GetBoolean());
        Assert.Equal([$"1|{Product}|A-1|Lamp|10|2|20|null"], order.GetProperty("lines").EnumerateArray().Select(PlaceOrderTests.Line));
        await AssertProblemAsync(await SendAsCustomerAsync(app, HttpMethod.Get, me, $"/my/orders/{theirs}"), HttpStatusCode.NotFound, "not-found");
        await AssertProblemAsync(await SendAsCustomerAsync(app, HttpMethod.Get, me, $"/my/orders/{Guid.NewGuid()}"), HttpStatusCode.NotFound, "not-found");
    }

    [Fact]
    public async Task StaffAreRefused()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Get, manager, "/my/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Get, manager, $"/my/orders/{Guid.NewGuid()}")).StatusCode);
    }

    internal static readonly Guid Product = Guid.Parse("0195f0aa-0000-7000-8000-000000000001");

    internal static async Task<Guid> OrderAsync(OrderApp app, Guid customer, long number, DateTimeOffset placedAt, int quantity, Guid? status = null, string tenant = Tenant, string email = "c@acme.test")
    {
        var id = Guid.CreateVersion7();
        await app.ExecuteAsync(
            """
            INSERT INTO orders ("TenantId", "Id", "Number", "CustomerId", "CustomerEmail", "NormalizedCustomerEmail", "StatusId", "Currency", "Total", "IdempotencyKey", "PlacedAt")
            VALUES (@tenant, @id, @number, @customer, @email, upper(@email), @status, 'EUR', 10 * @quantity, @key, @placed);
            INSERT INTO order_lines ("TenantId", "OrderId", "LineNumber", "ProductId", "Sku", "Name", "UnitPrice", "Quantity", "LineTotal")
            VALUES (@tenant, @id, 1, @product, 'A-1', 'Lamp', 10, @quantity, 10 * @quantity);
            """,
            ("tenant", tenant), ("id", id), ("number", number), ("customer", customer), ("status", status ?? OrderStatuses.WaitingForStockValue.Id),
            ("quantity", quantity), ("key", Guid.NewGuid()), ("placed", placedAt), ("product", Product), ("email", email));
        return id;
    }

    private static async Task<JsonElement> ListAsync(OrderApp app, Guid customer, string query)
    {
        var response = await SendAsCustomerAsync(app, HttpMethod.Get, customer, "/my/orders" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await JsonAsync(response);
    }

    private static List<string> Items(JsonElement page) =>
    [
        .. page.GetProperty("items").EnumerateArray().Select(i =>
            $"{i.GetProperty("number").GetInt64()}|{i.GetProperty("status").GetString()}|{i.GetProperty("units").GetInt32()}|{i.GetProperty("total").GetDecimal():0.####}|{i.GetProperty("currency").GetString()}"),
    ];

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
