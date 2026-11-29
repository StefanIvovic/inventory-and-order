using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using Wolverine;

namespace BuildingBlocks.Messaging.Tests;

[Collection(SequentialMessaging.Name)]
public sealed class PreDeclaredQueueTests(MessagingFixture infra)
{
    [Fact]
    public async Task AQueueDeclaredBeforeAnyServiceKeepsMessagesPublishedBeforeItsConsumerStarts()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var queue = TestServiceHost.UniqueName("late");
        await using (var connection = await RawMessages.ConnectAsync(infra))
        await using (var channel = await connection.CreateChannelAsync(cancellationToken: cancellation))
        {
            await channel.ExchangeDeclareAsync($"{RoutingTests.Publisher}.events", ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: cancellation);
            await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = "wolverine-dead-letter-queue",
                ["x-queue-type"] = "classic",
            }, cancellationToken: cancellation);
            await channel.QueueBindAsync(queue, $"{RoutingTests.Publisher}.events", RoutingExtensions.IdentityOf<WidgetCreated>(), cancellationToken: cancellation);
        }

        await using (var publisher = await StartAsync(RoutingTests.Publisher, o => o.PublishEvent<WidgetCreated>()))
        {
            await publisher.App.Services.GetRequiredService<IMessageBus>()
                .PublishAsync(new WidgetCreated(Guid.NewGuid(), "early"), new DeliveryOptions { TenantId = "acme" });
            await Task.Delay(TimeSpan.FromSeconds(3), cancellation);
        }

        await using var subscriber = await StartAsync(queue, o => o.SubscribeToEvent<WidgetCreated>().ListenToServiceQueue());

        await Waiting.UntilAsync(() => subscriber.Recorder.Count(nameof(WidgetCreated)) == 1, TimeSpan.FromSeconds(60), "the late consumer reads the message kept in its pre-declared queue");
    }

    private async Task<TestServiceHost> StartAsync(string serviceName, Action<WolverineOptions> routing) =>
        await TestServiceHost.StartAsync(
            serviceName,
            await infra.Postgres.CreateDatabaseAsync(TestContext.Current.CancellationToken),
            new Uri(infra.RabbitMq.ConnectionString),
            routing);
}
