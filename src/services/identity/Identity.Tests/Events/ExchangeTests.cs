using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace Identity.Tests.Events;

public sealed class ExchangeTests(ContainersFixture containers)
{
    [Fact]
    public async Task IdentityPublishesThroughOneTopicExchangeAndDeclaresNoPerEventExchanges()
    {
        await using var app = await IdentityApp.StartAsync(containers);
        var cancellation = TestContext.Current.CancellationToken;
        await using var connection = await new ConnectionFactory { Uri = new Uri(containers.RabbitMq.ConnectionString) }.CreateConnectionAsync(cancellation);

        await using (var channel = await connection.CreateChannelAsync(cancellationToken: cancellation))
        {
            await channel.ExchangeDeclareAsync("identity.events", ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: cancellation);
        }

        foreach (var old in new[] { "Identity.Contracts.TenantCreated", "Identity.Contracts.UserRegistered", "Identity.Contracts.UserDisabled" })
        {
            await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellation);
            await Assert.ThrowsAsync<OperationInterruptedException>(() => channel.ExchangeDeclarePassiveAsync(old, cancellation));
        }
    }
}
