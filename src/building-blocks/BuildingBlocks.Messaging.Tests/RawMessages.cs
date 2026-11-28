using System.Text;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using Wolverine;

namespace BuildingBlocks.Messaging.Tests;

public static class RawMessages
{
    public static async Task<BasicGetResult> CaptureAsync<T>(MessagingFixture infra, TestServiceHost publisher, T message)
        where T : notnull
    {
        var cancellation = TestContext.Current.CancellationToken;
        var capture = $"capture-{Guid.NewGuid():N}";
        await using var connection = await ConnectAsync(infra);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellation);
        await channel.QueueDeclareAsync(capture, durable: false, exclusive: true, autoDelete: true, cancellationToken: cancellation);
        await channel.QueueBindAsync(capture, $"{RoutingTests.Publisher}.events", RoutingExtensions.IdentityOf<T>(), cancellationToken: cancellation);

        await publisher.App.Services.GetRequiredService<IMessageBus>().PublishAsync(message, new DeliveryOptions { TenantId = "acme" });

        BasicGetResult? raw = null;
        await Waiting.UntilAsync(() =>
        {
            raw ??= channel.BasicGetAsync(capture, autoAck: true, cancellation).GetAwaiter().GetResult();
            return raw is not null;
        }, TimeSpan.FromSeconds(60), "the Wolverine-produced message reaches the capture queue");

        return raw!;
    }

    public static async Task RepublishAsync(MessagingFixture infra, BasicGetResult raw, string queue, string messageId, string? messageType = null)
    {
        var cancellation = TestContext.Current.CancellationToken;
        var original = raw.BasicProperties.Type;
        var headers = raw.BasicProperties.Headers?.ToDictionary(
            h => h.Key,
            h => messageType is not null && h.Value is byte[] bytes && Encoding.UTF8.GetString(bytes) == original ? Encoding.UTF8.GetBytes(messageType) : h.Value);
        await using var connection = await ConnectAsync(infra);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellation);
        var properties = new BasicProperties
        {
            Headers = headers,
            ContentType = raw.BasicProperties.ContentType,
            MessageId = messageId,
            CorrelationId = raw.BasicProperties.CorrelationId,
            Type = messageType ?? original,
            DeliveryMode = DeliveryModes.Persistent,
        };
        await channel.BasicPublishAsync(string.Empty, queue, mandatory: true, properties, raw.Body, cancellation);
    }

    public static async Task<IConnection> ConnectAsync(MessagingFixture infra) =>
        await new ConnectionFactory { Uri = new Uri(infra.RabbitMq.ConnectionString) }.CreateConnectionAsync(TestContext.Current.CancellationToken);
}
