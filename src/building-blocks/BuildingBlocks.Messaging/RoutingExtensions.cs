using System.Reflection;
using System.Text.RegularExpressions;
using Wolverine;
using Wolverine.Attributes;
using Wolverine.RabbitMQ;
using Wolverine.Util;

namespace BuildingBlocks.Messaging;

public static partial class RoutingExtensions
{
    public const string EventsExchangeSuffix = ".events";

    public static string IdentityOf<T>() => typeof(T).ToMessageTypeName();

    public static string EventsExchangeOf(string serviceName) => serviceName + EventsExchangeSuffix;

    public static WolverineOptions PublishEvent<T>(this WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var service = ServiceQueueOf(options);
        var identity = RequireIdentity<T>();
        var owner = OwnerOf(identity);
        if (!string.Equals(owner, service, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Service '{service}' cannot publish '{identity}' ({typeof(T).Name}): an integration event's identity must start with its publishing service's name.");
        }

        var exchange = EventsExchangeOf(service);
        options.ConfigureRabbitMq().DeclareExchange(exchange, e => e.ExchangeType = ExchangeType.Topic);
        options.PublishMessage<T>().ToRabbitTopics(exchange);
        return options;
    }

    public static WolverineOptions SubscribeToEvent<T>(this WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var queue = ServiceQueueOf(options);
        var identity = RequireIdentity<T>();
        options.ConfigureRabbitMq().DeclareExchange(EventsExchangeOf(OwnerOf(identity)), exchange =>
        {
            exchange.ExchangeType = ExchangeType.Topic;
            exchange.BindQueue(queue, identity);
        });
        return options;
    }

    public static WolverineOptions ListenToServiceQueue(this WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.ListenToRabbitQueue(ServiceQueueOf(options)).UseDurableInbox();
        return options;
    }

    private static string RequireIdentity<T>()
    {
        var attribute = typeof(T).GetCustomAttribute<MessageIdentityAttribute>();
        if (attribute is null)
        {
            throw new InvalidOperationException(
                $"{typeof(T).Name} has no [MessageIdentity]. Integration events need an explicit identity of the form '<service>.<event-name>.v<N>'.");
        }

        var identity = attribute.Alias ?? string.Empty;
        if (!IdentityFormat().IsMatch(identity))
        {
            throw new InvalidOperationException(
                $"{typeof(T).Name} has the identity '{identity}', which is not of the form '<service>.<event-name>.v<N>'.");
        }

        return identity;
    }

    private static string OwnerOf(string identity) => identity[..identity.IndexOf('.', StringComparison.Ordinal)];

    private static string ServiceQueueOf(WolverineOptions options) =>
        string.IsNullOrWhiteSpace(options.ServiceName)
            ? throw new InvalidOperationException("Call UseBuildingBlocksMessaging before configuring routing.")
            : options.ServiceName;

    [GeneratedRegex(@"^[a-z][a-z0-9]*\.[a-z][a-z0-9-]*\.v[1-9][0-9]*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentityFormat();
}
