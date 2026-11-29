using Wolverine;
using Wolverine.Attributes;

namespace BuildingBlocks.Messaging.Tests;

[Collection(SequentialMessaging.Name)]
public sealed class IdentityRuleTests(MessagingFixture infra)
{
    public static TheoryData<string, Action<WolverineOptions>, string> Refused => new()
    {
        { "publish without identity", o => o.PublishEvent<NoIdentity>(), nameof(NoIdentity) },
        { "subscribe without identity", o => o.SubscribeToEvent<NoIdentity>(), nameof(NoIdentity) },
        { "publish malformed identity", o => o.PublishEvent<MalformedIdentity>(), "Widget Created" },
        { "subscribe malformed identity", o => o.SubscribeToEvent<MalformedIdentity>(), "Widget Created" },
        { "publish unversioned identity", o => o.PublishEvent<UnversionedIdentity>(), "test.widget-renamed" },
        { "publish another service's identity", o => o.PublishEvent<ForeignIdentity>(), "other.widget-moved.v1" },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task RoutingRefusesTypesWithoutAValidOwnIdentity(string reason, Action<WolverineOptions> routing, string named)
    {
        var error = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await using var host = await TestServiceHost.StartAsync(
                RoutingTests.Publisher,
                await infra.Postgres.CreateDatabaseAsync(TestContext.Current.CancellationToken),
                new Uri(infra.RabbitMq.ConnectionString),
                routing);
        });

        Assert.True(Flatten(error).Any(e => e is InvalidOperationException && e.Message.Contains(named, StringComparison.Ordinal)), $"{reason}: {error}");
    }

    [Fact]
    public async Task SubscribingToAnotherServicesEventIsAllowed()
    {
        await using var host = await TestServiceHost.StartAsync(
            TestServiceHost.UniqueName("sub"),
            await infra.Postgres.CreateDatabaseAsync(TestContext.Current.CancellationToken),
            new Uri(infra.RabbitMq.ConnectionString),
            o => o.SubscribeToEvent<ForeignIdentity>().ListenToServiceQueue());

        Assert.NotNull(host.App);
    }

    private static IEnumerable<Exception> Flatten(Exception error)
    {
        for (var current = error; current is not null; current = current.InnerException)
        {
            yield return current;
            if (current is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions.SelectMany(Flatten))
                {
                    yield return inner;
                }
            }
        }
    }
}

public sealed record NoIdentity(Guid Id);

[MessageIdentity("Widget Created")]
public sealed record MalformedIdentity(Guid Id);

[MessageIdentity("test.widget-renamed")]
public sealed record UnversionedIdentity(Guid Id);

[MessageIdentity("other.widget-moved.v1")]
public sealed record ForeignIdentity(Guid Id);
