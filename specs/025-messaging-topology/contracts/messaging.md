# Contract: BuildingBlocks.Messaging 0.6.0 routing helpers

The helper names and call sites stay the same. What they do changes, so 0.6.0 is a breaking MINOR release before 1.0.

## `PublishEvent<T>()`

- **Checks first**: it requires `T` to carry `[MessageIdentity]` matching the identity format in [data-model.md](../data-model.md). If it doesn't, it throws `InvalidOperationException` when Wolverine is configured, naming the type.
- **Owner check**: it requires the identity's first segment to equal `options.ServiceName`. If it doesn't, it throws, naming the identity and the service.
- **Exchange**: it declares `<service>.events` as a durable topic exchange.
- **Routing**: it routes `T` there by topic, so the routing key is the identity.
- **No per-type exchange**: it no longer declares an exchange named after the type.

## `SubscribeToEvent<T>()`

- **Checks**: the same identity check as `PublishEvent<T>`.
- **Exchange**: it declares the publisher's exchange `<first segment>.events` (topic, durable).
- **Binding**: it binds the service queue (`options.ServiceName`) to that exchange with the exact key, the identity. Wildcards can't be expressed.
- **Must be called after**: `UseBuildingBlocksMessaging`, as today.

## `ListenToServiceQueue()`

Unchanged: it listens to the durable queue named after the service, with the durable inbox. The queue keeps Wolverine's default arguments (research R6). Commands use the same queue later.

## `UseBuildingBlocksMessaging(settings)`

Adds `UnknownMessageBehavior.DeadLetterQueue`. Everything else is unchanged.

## `IdentityOf<T>()`

Still returns the message type name, which is now always the explicit identity.

## Not changed

- **Permission invalidation**: `UseBuildingBlocksPermissionInvalidation` and the `<service>.permission-assignments` fanout with its per-instance buffered queues.

## Contracts packages (`<Service>.Contracts`)

- **Records**: every integration message is a record with `[MessageIdentity("<service>.<event>.v<N>")]`.
- **Dependency**: the package references `WolverineFx` (central version per service) for the attribute.
- **Test**: every contracts project has a test asserting that each public message type carries an identity with the service's own prefix and that no two types share one.
