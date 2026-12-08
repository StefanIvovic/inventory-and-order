using System.Text;
using System.Text.Json;
using BuildingBlocks.Testing;
using RabbitMQ.Client;
using static Product.Tests.CatalogApi;

namespace Product.Tests;

public sealed class ProductEventTests(ContainersFixture containers) : IAsyncLifetime
{
    private static readonly string[] Identities =
        ["product.product-created.v1", "product.product-updated.v1", "product.product-archived.v1", "product.product-restored.v1"];

    private readonly RabbitMqFixture broker = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await broker.InitializeAsync();

    public async ValueTask DisposeAsync() => await broker.DisposeAsync();

    [Fact]
    public async Task EachChangePublishesExactlyOneEventWithTheFullStateAndVersion()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        await using var capture = await CaptureAsync();

        var id = await CreateAsync(app, admin, "Shirt-1", 10m, name: "Red shirt");
        await SendAsync(app, HttpMethod.Put, admin, $"/products/{id}", new { name = "Blue shirt", description = "Linen", price = 12.5m, currency = "USD" });
        await SendAsync(app, HttpMethod.Post, admin, $"/products/{id}/archive");
        await SendAsync(app, HttpMethod.Post, admin, $"/products/{id}/restore");

        var events = await capture.TakeAsync(4);
        Assert.Equal(Identities, events.Select(e => e.Key));
        Assert.All(events, e => Assert.Equal(Tenant, e.TenantId));
        Assert.Equal($"{id}|acme|Shirt-1|Red shirt||10|EUR|active|1", Body(events[0].Body));
        Assert.Equal($"{id}|acme|Shirt-1|Blue shirt|Linen|12.5|USD|active|2", Body(events[1].Body));
        Assert.Equal($"{id}|acme|Shirt-1|Blue shirt|Linen|12.5|USD|archived|3", Body(events[2].Body));
        Assert.Equal($"{id}|acme|Shirt-1|Blue shirt|Linen|12.5|USD|active|4", Body(events[3].Body));
    }

    [Fact]
    public async Task RefusedAndNoOpRequestsPublishNothing()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var id = await CreateAsync(app, admin, "A", 5m, name: "Same");
        await using var capture = await CaptureAsync();

        await SendAsync(app, HttpMethod.Put, admin, $"/products/{id}", new { name = "Same", price = 5m, currency = "EUR" });
        await SendAsync(app, HttpMethod.Post, admin, $"/products/{id}/restore");
        await SendAsync(app, HttpMethod.Post, admin, "/products", new { sku = "A", name = "Dup", price = 1m });
        await SendAsync(app, HttpMethod.Post, admin, "/products", new { sku = "bad sku", name = "N", price = 1m });
        await SendAsync(app, HttpMethod.Put, admin, $"/products/{id}", new { name = "N", price = 1m, currency = "EUR", sku = "B" });

        await Task.Delay(TimeSpan.FromSeconds(3), Cancellation);
        Assert.Empty(await capture.TakeAvailableAsync());
    }

    private static string Body(JsonElement e) =>
        $"{e.GetProperty("productId")}|{e.GetProperty("tenantId")}|{e.GetProperty("sku")}|{e.GetProperty("name")}|{(e.GetProperty("description").ValueKind == JsonValueKind.Null ? "" : e.GetProperty("description").GetString())}|{e.GetProperty("price")}|{e.GetProperty("currency")}|{e.GetProperty("status")}|{e.GetProperty("version").GetInt64()}";

    private async Task<Capture> CaptureAsync()
    {
        var connection = await new ConnectionFactory { Uri = new Uri(broker.ConnectionString) }.CreateConnectionAsync(Cancellation);
        var channel = await connection.CreateChannelAsync(cancellationToken: Cancellation);
        var queue = $"capture-{Guid.NewGuid():N}";
        await channel.ExchangeDeclareAsync("product.events", ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: Cancellation);
        await channel.QueueDeclareAsync(queue, durable: false, exclusive: true, autoDelete: true, cancellationToken: Cancellation);
        foreach (var identity in Identities)
        {
            await channel.QueueBindAsync(queue, "product.events", identity, cancellationToken: Cancellation);
        }

        return new Capture(connection, channel, queue);
    }

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers, rabbitMq: broker.ConnectionString);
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
