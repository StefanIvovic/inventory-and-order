using System.Text;
using System.Text.Json;
using BuildingBlocks.Testing;
using Inventory.Api.Authorization;
using RabbitMQ.Client;
using static Inventory.Tests.StockApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class StockEventTests(ContainersFixture containers) : IAsyncLifetime
{
    private const string Identity = "inventory.stock-changed.v1";
    private const string Availability = "inventory.product-availability-changed.v1";

    private readonly RabbitMqFixture broker = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await broker.InitializeAsync();

    public async ValueTask DisposeAsync() => await broker.DisposeAsync();

    [Fact]
    public async Task EachReceiptAndAdjustmentPublishesOneEventWithTheNewTotals()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app, "Sku-1");
        var north = await WarehouseAsync(app, "North");
        var south = await WarehouseAsync(app, "South");
        await using var capture = await CaptureAsync();

        var (first, _) = await ReceivedAsync(app, operatorId, product, north, 5);
        var (second, _) = await ReceivedAsync(app, operatorId, product, south, 3);
        var adjusted = await JsonAsync(await AdjustAsync(app, operatorId, new { productId = product, warehouseId = north, quantity = -2, reason = "lost" }, Guid.NewGuid().ToString()));

        var events = await capture.TakeAsync(3);
        Assert.All(events, e => Assert.Equal(Identity, e.Key));
        Assert.All(events, e => Assert.Equal(Tenant, e.TenantId));
        Assert.Equal(
            [
                $"acme|{product}|Sku-1|{north}|North|{first}|5|5|1",
                $"acme|{product}|Sku-1|{south}|South|{second}|3|8|2",
                $"acme|{product}|Sku-1|{north}|North|{adjusted.GetProperty("entryId").GetGuid()}|3|6|3",
            ],
            events.Select(e => Body(e.Body)));
    }

    [Fact]
    public async Task EachReceiptAndAdjustmentAlsoPublishesTheProductsAvailability()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app, "Sku-1");
        var north = await WarehouseAsync(app, "North");
        var south = await WarehouseAsync(app, "South");
        await using var capture = await CaptureAsync(Availability);

        await ReceivedAsync(app, operatorId, product, north, 5);
        await ReceivedAsync(app, operatorId, product, south, 3);
        await AdjustAsync(app, operatorId, new { productId = product, warehouseId = north, quantity = -2, reason = "lost" }, Guid.NewGuid().ToString());

        var events = await capture.TakeAsync(3);
        Assert.All(events, e => Assert.Equal(Availability, e.Key));
        Assert.All(events, e => Assert.Equal(Tenant, e.TenantId));
        Assert.Equal(
            [
                $"acme|{product}|Sku-1|5|0|5|1",
                $"acme|{product}|Sku-1|8|0|8|2",
                $"acme|{product}|Sku-1|6|0|6|3",
            ],
            events.Select(e => AvailabilityBody(e.Body)));
    }

    [Fact]
    public async Task RepeatsAndRefusalsPublishNothing()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var key = Guid.NewGuid().ToString();
        var body = new { productId = product, warehouseId = warehouse, quantity = 2 };
        await ReceiveAsync(app, operatorId, body, key);
        await using var capture = await CaptureAsync(Identity, Availability);

        await ReceiveAsync(app, operatorId, body, key);
        await ReceiveAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 9 }, key);
        await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = -5, reason = "lost" }, Guid.NewGuid().ToString());
        await ReceiveAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 0 }, Guid.NewGuid().ToString());

        await Task.Delay(TimeSpan.FromSeconds(3), Cancellation);
        Assert.Empty(await capture.TakeAvailableAsync());
    }

    [Fact]
    public async Task VersionsIncreasePerProduct()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var lamp = await ProductAsync(app, "LAMP");
        var desk = await ProductAsync(app, "DESK");
        var warehouse = await WarehouseAsync(app, "Main-1");
        await using var capture = await CaptureAsync();

        await ReceivedAsync(app, operatorId, lamp, warehouse, 1);
        await ReceivedAsync(app, operatorId, desk, warehouse, 1);
        await ReceivedAsync(app, operatorId, lamp, warehouse, 1);

        var events = await capture.TakeAsync(3);
        Assert.Equal(["LAMP|1", "DESK|1", "LAMP|2"], events.Select(e => $"{e.Body.GetProperty("sku")}|{e.Body.GetProperty("version")}"));
    }

    private static string Body(JsonElement e) =>
        $"{e.GetProperty("tenantId")}|{e.GetProperty("productId")}|{e.GetProperty("sku")}|{e.GetProperty("warehouseId")}|{e.GetProperty("warehouseCode")}|{e.GetProperty("entryId")}|{e.GetProperty("warehouseOnHand")}|{e.GetProperty("productOnHand")}|{e.GetProperty("version")}";

    private static string AvailabilityBody(JsonElement e) =>
        $"{e.GetProperty("tenantId")}|{e.GetProperty("productId")}|{e.GetProperty("sku")}|{e.GetProperty("onHand")}|{e.GetProperty("reserved")}|{e.GetProperty("available")}|{e.GetProperty("version")}";

    private Task<Capture> CaptureAsync() => CaptureAsync(Identity);

    private async Task<Capture> CaptureAsync(params string[] keys)
    {
        var connection = await new ConnectionFactory { Uri = new Uri(broker.ConnectionString) }.CreateConnectionAsync(Cancellation);
        var channel = await connection.CreateChannelAsync(cancellationToken: Cancellation);
        var queue = $"capture-{Guid.NewGuid():N}";
        await channel.ExchangeDeclareAsync("inventory.events", ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: Cancellation);
        await channel.QueueDeclareAsync(queue, durable: false, exclusive: true, autoDelete: true, cancellationToken: Cancellation);
        foreach (var key in keys)
        {
            await channel.QueueBindAsync(queue, "inventory.events", key, cancellationToken: Cancellation);
        }

        return new Capture(connection, channel, queue);
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers, rabbitMq: broker.ConnectionString);
        await app.WaitUntilMigratedAsync();
        return app;
    }

    private sealed record Captured(string Key, string? TenantId, JsonElement Body);

    private sealed class Capture(IConnection connection, IChannel channel, string queue) : IAsyncDisposable
    {
        public async Task<IReadOnlyList<Captured>> TakeAsync(int count)
        {
            var taken = new List<Captured>();
            var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
            while (taken.Count < count && DateTimeOffset.UtcNow < deadline)
            {
                taken.AddRange(await TakeAvailableAsync());
                await Task.Delay(100, Cancellation);
            }

            Assert.True(taken.Count == count, $"expected {count} events, got {taken.Count}");
            return taken;
        }

        public async Task<IReadOnlyList<Captured>> TakeAvailableAsync()
        {
            var taken = new List<Captured>();
            while (await channel.BasicGetAsync(queue, autoAck: true, Cancellation) is { } message)
            {
                var headers = message.BasicProperties.Headers;
                var tenant = headers is not null && headers.TryGetValue("tenant-id", out var value) && value is byte[] bytes ? Encoding.UTF8.GetString(bytes) : null;
                taken.Add(new Captured(message.RoutingKey, tenant, JsonDocument.Parse(message.Body).RootElement.Clone()));
            }

            return taken;
        }

        public async ValueTask DisposeAsync()
        {
            await channel.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
