using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace Inventory.Tests;

public sealed record CapturedEvent(string Key, string? TenantId, JsonElement Body);

public sealed class EventCapture : IAsyncDisposable
{
    private readonly IConnection connection;
    private readonly IChannel channel;
    private readonly string queue;

    private EventCapture(IConnection connection, IChannel channel, string queue)
    {
        this.connection = connection;
        this.channel = channel;
        this.queue = queue;
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static async Task<EventCapture> StartAsync(string broker, params string[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var connection = await new ConnectionFactory { Uri = new Uri(broker) }.CreateConnectionAsync(Cancellation);
        var channel = await connection.CreateChannelAsync(cancellationToken: Cancellation);
        var queue = $"capture-{Guid.NewGuid():N}";
        await channel.ExchangeDeclareAsync("inventory.events", ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: Cancellation);
        await channel.QueueDeclareAsync(queue, durable: false, exclusive: true, autoDelete: true, cancellationToken: Cancellation);
        foreach (var key in keys)
        {
            await channel.QueueBindAsync(queue, "inventory.events", key, cancellationToken: Cancellation);
        }

        return new EventCapture(connection, channel, queue);
    }

    public async Task<IReadOnlyList<CapturedEvent>> TakeAsync(int count)
    {
        var taken = new List<CapturedEvent>();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (taken.Count < count && DateTimeOffset.UtcNow < deadline)
        {
            taken.AddRange(await TakeAvailableAsync());
            await Task.Delay(100, Cancellation);
        }

        Assert.True(taken.Count == count, $"expected {count} events, got {taken.Count}");
        return taken;
    }

    public async Task<IReadOnlyList<CapturedEvent>> TakeAvailableAsync()
    {
        var taken = new List<CapturedEvent>();
        while (await channel.BasicGetAsync(queue, autoAck: true, Cancellation) is { } message)
        {
            var headers = message.BasicProperties.Headers;
            var tenant = headers is not null && headers.TryGetValue("tenant-id", out var value) && value is byte[] bytes ? Encoding.UTF8.GetString(bytes) : null;
            taken.Add(new CapturedEvent(message.RoutingKey, tenant, JsonDocument.Parse(message.Body).RootElement.Clone()));
        }

        return taken;
    }

    public async ValueTask DisposeAsync()
    {
        await channel.DisposeAsync();
        await connection.DisposeAsync();
    }
}
