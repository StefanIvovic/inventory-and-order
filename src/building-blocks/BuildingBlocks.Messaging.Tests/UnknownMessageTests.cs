using RabbitMQ.Client;

namespace BuildingBlocks.Messaging.Tests;

[Collection(SequentialMessaging.Name)]
public sealed class UnknownMessageTests(MessagingFixture infra)
{
    private const string DeadLetterQueue = "wolverine-dead-letter-queue";

    [Fact]
    public async Task AMessageWithNoHandlerIsMovedToTheDeadLetterQueue()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var rabbit = new Uri(infra.RabbitMq.ConnectionString);
        await using var subscriber = await TestServiceHost.StartAsync(TestServiceHost.UniqueName("sub"), await infra.Postgres.CreateDatabaseAsync(cancellation), rabbit, o => o.SubscribeToEvent<WidgetCreated>().ListenToServiceQueue());
        await using var publisher = await TestServiceHost.StartAsync(RoutingTests.Publisher, await infra.Postgres.CreateDatabaseAsync(cancellation), rabbit, o => o.PublishEvent<WidgetCreated>());
        var raw = await RawMessages.CaptureAsync(infra, publisher, new WidgetCreated(Guid.NewGuid(), "unknown"));
        await Waiting.UntilAsync(() => subscriber.Recorder.Count(nameof(WidgetCreated)) == 1, TimeSpan.FromSeconds(60), "the known message is handled");

        var messageId = Guid.NewGuid().ToString();
        await RawMessages.RepublishAsync(infra, raw, subscriber.ServiceName, messageId, "test.nobody-handles-this.v1");

        await using var connection = await RawMessages.ConnectAsync(infra);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellation);
        var found = false;
        await Waiting.UntilAsync(() =>
        {
            var next = channel.BasicGetAsync(DeadLetterQueue, autoAck: true, cancellation).GetAwaiter().GetResult();
            found |= next?.BasicProperties.MessageId == messageId;
            return found;
        }, TimeSpan.FromSeconds(60), "the unknown message reaches the dead-letter queue");

        Assert.Equal(1, subscriber.Recorder.Count(nameof(WidgetCreated)));
    }
}
