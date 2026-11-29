using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace BuildingBlocks.Messaging.Tests;

[Collection(SequentialMessaging.Name)]
public sealed class DeadLetterQueueTests(MessagingFixture infra)
{
    [Fact]
    public async Task EachServiceDeadLettersIntoItsOwnQueue()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var name = TestServiceHost.UniqueName("dlq");
        await using var host = await TestServiceHost.StartAsync(
            name,
            await infra.Postgres.CreateDatabaseAsync(cancellation),
            new Uri(infra.RabbitMq.ConnectionString),
            o => o.SubscribeToEvent<WidgetCreated>().ListenToServiceQueue());

        await using var connection = await RawMessages.ConnectAsync(infra);
        await using (var channel = await connection.CreateChannelAsync(cancellationToken: cancellation))
        {
            await channel.QueueDeclareAsync(name, durable: true, exclusive: false, autoDelete: false, arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = $"{name}.dead-letters",
                ["x-queue-type"] = "classic",
            }, cancellationToken: cancellation);
            await channel.ExchangeDeclareAsync($"{name}.dead-letters", ExchangeType.Fanout, durable: true, autoDelete: false, cancellationToken: cancellation);
            await channel.QueueDeclarePassiveAsync($"{name}.dead-letters", cancellation);
        }

        await using (var channel = await connection.CreateChannelAsync(cancellationToken: cancellation))
        {
            await Assert.ThrowsAsync<OperationInterruptedException>(() => channel.QueueDeclareAsync(name, durable: true, exclusive: false, autoDelete: false, arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = "wolverine-dead-letter-queue",
                ["x-queue-type"] = "classic",
            }, cancellationToken: cancellation));
        }
    }
}
