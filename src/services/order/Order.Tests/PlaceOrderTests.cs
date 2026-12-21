using System.Net;
using System.Text.Json;
using Inventory.Contracts;
using RabbitMQ.Client;
using static Order.Tests.GetCartTests;
using static Order.Tests.OrderApi;

namespace Order.Tests;

public sealed class PlaceOrderTests(ContainersFixture containers)
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PlacingCopiesTheCartIntoAWaitingOrderEmptiesTheCartAndAsksInventoryToReserve()
    {
        await using var app = await MigratedAsync();
        var customer = await CustomerAsync(app, "Buyer@Acme.test");
        var lamp = await ProductAsync(app, "Lamp", 12.5m, available: 10);
        var desk = await ProductAsync(app, "Desk", 100m, available: 10);
        await CartLinesAsync(app, customer, "EUR", (lamp, 3), (desk, 1));

        var response = await PlaceAsync(app, customer, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await JsonAsync(response);
        var id = order.GetProperty("id").GetGuid();
        Assert.Equal($"/my/orders/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal(1001, order.GetProperty("number").GetInt64());
        Assert.Equal("waiting-for-stock", order.GetProperty("status").GetString());
        Assert.Equal("EUR", order.GetProperty("currency").GetString());
        Assert.Equal(137.5m, order.GetProperty("total").GetDecimal());
        Assert.False(order.GetProperty("actions").GetProperty("canCancel").GetBoolean());
        Assert.False(order.TryGetProperty("customerEmail", out _));
        Assert.Equal(
            [$"1|{lamp}|SKU-1|Lamp|12.5|3|37.5|null", $"2|{desk}|SKU-1|Desk|100|1|100|null"],
            order.GetProperty("lines").EnumerateArray().Select(Line));
        Assert.Empty((await CartAsync(app, customer)).GetProperty("lines").EnumerateArray());
        Assert.Equal("Buyer@Acme.test|BUYER@ACME.TEST", await app.ScalarAsync<string>(
            "SELECT \"CustomerEmail\" || '|' || \"NormalizedCustomerEmail\" FROM orders WHERE \"Id\" = @id", ("id", id)));

        var reserve = await ReserveStockAsync(id);
        Assert.Equal(Tenant, reserve.TenantId);
        Assert.Equal([$"{lamp}|3", $"{desk}|1"], reserve.Lines.Select(l => $"{l.ProductId}|{l.Quantity}"));
    }

    [Fact]
    public async Task NumbersCountUpPerShop()
    {
        await using var app = await MigratedAsync();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);
        var numbers = new List<long>();
        for (var i = 0; i < 2; i++)
        {
            var customer = Guid.NewGuid();
            await CartLinesAsync(app, customer, "EUR", (lamp, 1));
            numbers.Add((await JsonAsync(await PlaceAsync(app, customer, Guid.NewGuid()))).GetProperty("number").GetInt64());
        }

        Assert.Equal([1001L, 1002L], numbers);
    }

    [Fact]
    public async Task AnEmptyCartIsRefused()
    {
        await using var app = await MigratedAsync();

        await AssertProblemAsync(await PlaceAsync(app, Guid.NewGuid(), Guid.NewGuid()), HttpStatusCode.UnprocessableEntity, "cart-empty");

        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM orders"));
    }

    [Fact]
    public async Task ACartWithAnUnavailableLineIsRefusedAndKept()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);
        var desk = await ProductAsync(app, "Desk", 10m, available: 1);
        await CartLinesAsync(app, customer, "EUR", (lamp, 1), (desk, 2));

        await AssertProblemAsync(await PlaceAsync(app, customer, Guid.NewGuid()), HttpStatusCode.UnprocessableEntity, "cart-not-orderable");

        Assert.Equal(2, (await CartAsync(app, customer)).GetProperty("lines").GetArrayLength());
        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM orders"));
    }

    [Fact]
    public async Task TheSameKeyTwiceGivesOneOrderAnd200OnTheRepeat()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);
        await CartLinesAsync(app, customer, "EUR", (lamp, 1));
        var key = Guid.NewGuid();

        var first = await PlaceAsync(app, customer, key);
        var repeat = await PlaceAsync(app, customer, key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        Assert.Equal((await JsonAsync(first)).GetProperty("id").GetGuid(), (await JsonAsync(repeat)).GetProperty("id").GetGuid());
        Assert.Equal(1L, await app.ScalarAsync<long>("SELECT count(*) FROM orders"));
    }

    [Fact]
    public async Task TwoConcurrentPlacementsWithOneKeyGiveOneOrder()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);
        await CartLinesAsync(app, customer, "EUR", (lamp, 1));
        var key = Guid.NewGuid();

        var answers = await Task.WhenAll(PlaceAsync(app, customer, key), PlaceAsync(app, customer, key));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Created], answers.Select(a => a.StatusCode).Order());
        Assert.Equal(1L, await app.ScalarAsync<long>("SELECT count(*) FROM orders"));
    }

    [Fact]
    public async Task AKeyAnotherCustomerUsedIsRefused()
    {
        await using var app = await MigratedAsync();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await CartLinesAsync(app, first, "EUR", (lamp, 1));
        await CartLinesAsync(app, second, "EUR", (lamp, 1));
        var key = Guid.NewGuid();
        await PlaceAsync(app, first, key);

        await AssertProblemAsync(await PlaceAsync(app, second, key), HttpStatusCode.UnprocessableEntity, "idempotency-key-reused");

        Assert.Single((await CartAsync(app, second)).GetProperty("lines").EnumerateArray());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-uuid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task AMissingOrMalformedKeyIsRefused(string? key)
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        await CartLinesAsync(app, customer, "EUR", (await ProductAsync(app, "Lamp", 10m, available: 10), 1));

        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/orders");
        request.Headers.Authorization = new("Bearer", OrderApp.CustomerToken(customer, Tenant));
        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        await AssertProblemAsync(await client.SendAsync(request, Cancellation), HttpStatusCode.BadRequest, "idempotency-key-missing");
    }

    [Fact]
    public async Task StaffAreRefused()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);

        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/orders");
        request.Headers.Authorization = new("Bearer", OrderApp.StaffToken(manager, Tenant));
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request, Cancellation)).StatusCode);
    }

    internal static async Task<HttpResponseMessage> PlaceAsync(OrderApp app, Guid customer, Guid key)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/orders");
        request.Headers.Authorization = new("Bearer", OrderApp.CustomerToken(customer, Tenant));
        request.Headers.Add("Idempotency-Key", key.ToString());
        var response = await client.SendAsync(request, Cancellation);
        await response.Content.LoadIntoBufferAsync(Cancellation);
        return response;
    }

    internal static async Task<Guid> CustomerAsync(OrderApp app, string email)
    {
        var customer = Guid.NewGuid();
        await app.ExecuteAsync(
            "INSERT INTO local_users (\"TenantId\", \"UserId\", \"UserType\", \"Email\", \"NormalizedEmail\", \"IsDisabled\") VALUES (@tenant, @user, 'customer', @email, upper(@email), false)",
            ("tenant", Tenant), ("user", customer), ("email", email));
        return customer;
    }

    internal static string Line(JsonElement line) =>
        $"{line.GetProperty("lineNumber").GetInt32()}|{line.GetProperty("productId").GetGuid()}|{line.GetProperty("sku").GetString()}|{line.GetProperty("name").GetString()}|{line.GetProperty("unitPrice").GetDecimal():0.####}|{line.GetProperty("quantity").GetInt32()}|{line.GetProperty("lineTotal").GetDecimal():0.####}|{(line.GetProperty("shortBy").ValueKind == JsonValueKind.Null ? "null" : line.GetProperty("shortBy").GetInt64().ToString(System.Globalization.CultureInfo.InvariantCulture))}";

    private async Task<ReserveStock> ReserveStockAsync(Guid orderId)
    {
        await using var connection = await new ConnectionFactory { Uri = new Uri(containers.RabbitMq.ConnectionString) }.CreateConnectionAsync(Cancellation);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: Cancellation);
        ReserveStock? found = null;
        await Eventually.TrueAsync(
            async () =>
            {
                var message = await channel.BasicGetAsync("inventory", autoAck: true, Cancellation);
                if (message is null)
                {
                    return false;
                }

                var reserve = JsonSerializer.Deserialize<ReserveStock>(message.Body.Span, Web);
                if (reserve?.OrderId == orderId)
                {
                    found = reserve;
                }

                return found is not null;
            },
            "ReserveStock reaches Inventory's queue",
            30);
        return found!;
    }

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
