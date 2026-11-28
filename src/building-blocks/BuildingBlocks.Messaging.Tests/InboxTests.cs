using RabbitMQ.Client;

namespace BuildingBlocks.Messaging.Tests;

[Collection(SequentialMessaging.Name)]
public sealed class InboxTests(MessagingFixture infra)
{
    [Fact]
    public async Task SameMessageIdDeliveredTwiceIsHandledOnce()
    {
        var (subscriber, publisher, raw) = await CaptureWolverineMessageAsync();
        await using (subscriber)
        await using (publisher)
        {
            await Waiting.UntilAsync(() => subscriber.Recorder.Count(nameof(WidgetCreated)) == 1, TimeSpan.FromSeconds(60), "the original delivery is handled");

            await RawMessages.RepublishAsync(infra, raw, subscriber.ServiceName, raw.BasicProperties.MessageId!);
            await RawMessages.RepublishAsync(infra, raw, subscriber.ServiceName, raw.BasicProperties.MessageId!);
            await Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            Assert.Equal(1, subscriber.Recorder.Count(nameof(WidgetCreated)));
        }
    }

    [Fact]
    public async Task DifferentMessageIdsWithSameBodyAreBothHandled()
    {
        var (subscriber, publisher, raw) = await CaptureWolverineMessageAsync();
        await using (subscriber)
        await using (publisher)
        {
            await Waiting.UntilAsync(() => subscriber.Recorder.Count(nameof(WidgetCreated)) == 1, TimeSpan.FromSeconds(60), "the original delivery is handled");

            await RawMessages.RepublishAsync(infra, raw, subscriber.ServiceName, Guid.NewGuid().ToString());

            await Waiting.UntilAsync(() => subscriber.Recorder.Count(nameof(WidgetCreated)) == 2, TimeSpan.FromSeconds(60), "a message with a new id is handled as a new message");
        }
    }

    private async Task<(TestServiceHost Subscriber, TestServiceHost Publisher, BasicGetResult Raw)> CaptureWolverineMessageAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var rabbit = new Uri(infra.RabbitMq.ConnectionString);
        var subscriber = await TestServiceHost.StartAsync(TestServiceHost.UniqueName("sub"), await infra.Postgres.CreateDatabaseAsync(cancellation), rabbit, o => o.SubscribeToEvent<WidgetCreated>().ListenToServiceQueue());
        var publisher = await TestServiceHost.StartAsync(RoutingTests.Publisher, await infra.Postgres.CreateDatabaseAsync(cancellation), rabbit, o => o.PublishEvent<WidgetCreated>());

        var raw = await RawMessages.CaptureAsync(infra, publisher, new WidgetCreated(Guid.NewGuid(), "captured"));
        return (subscriber, publisher, raw);
    }
}
