# Data Model: Messaging Topology

There are no database changes. The model is the broker layout and the file that declares it.

## Integration exchange

| Field | Value |
|---|---|
| Name | `<service>.events`, for example `identity.events` |
| Type | `topic` |
| Durable | true |
| Auto-delete | false |
| Arguments | none |
| Owner | the publishing service; only it publishes to it |

## Message identity

- **Format**: `<service>.<event-name>.v<N>`, matching `^[a-z][a-z0-9]*\.[a-z][a-z0-9-]*\.v[1-9][0-9]*$`.
- **Parts**:
  - `<service>` is the publishing service's name, equal to its Wolverine service name;
  - `<event-name>` is kebab-case;
  - `N` starts at 1.
- **Uses**: the identity is both the Wolverine message type name on the wire and the routing key.
- **Changes**: identities are permanent. A breaking change adds a new record with `v<N+1>`, published next to the old one (constitution II).

Identity's events in 0.2.0:

| Record | Identity |
|---|---|
| `TenantCreated(TenantId, AdminUserId)` | `identity.tenant-created.v1` |
| `UserRegistered(UserId, TenantId, UserType, Email)` | `identity.user-registered.v1` |
| `UserDisabled(UserId, TenantId)` | `identity.user-disabled.v1` |

## Service queue

| Field | Value |
|---|---|
| Name | the consuming service's name, for example `product` |
| Type | classic |
| Durable | true; not exclusive; not auto-delete |
| Arguments | `x-dead-letter-exchange = wolverine-dead-letter-queue`, `x-queue-type = classic` (exactly what Wolverine declares, research R6) |
| Bindings | from `<publisher>.events`, one per handled identity, exact key, no wildcards |
| Carries | the integration events it subscribed to, and later the commands sent to the service |

## Dead-letter objects

The exchange `wolverine-dead-letter-queue` (fanout, durable), the queue `wolverine-dead-letter-queue` (classic, durable, `x-queue-type = classic`), and the binding between them with routing key `wolverine-dead-letter-queue`. Wolverine declares them all, so the file declares them too.

## Topology file

- **Path**: `deploy/infra/rabbitmq/topology.json`.
- **Format**: RabbitMQ's definitions format for one virtual host, with only the `exchanges`, `queues` and `bindings` arrays. No users, permissions, virtual hosts, policies or parameters.
- **Contents in 025**:
  - the exchange `identity.events`
  - the dead-letter exchange and queue, and the binding between them
  - no service queues; Product's `product` queue and its three bindings come in 026
- **Rules**:
  - every durable object a service declares must be in the file, and every object in the file must exist once the stack is up (research R7);
  - per-instance internal queues, the `*.permission-assignments` exchanges, Wolverine reply queues and `amq.*` are excluded.

## Not in the topology

- **Internal broadcast exchanges**: `<service>.permission-assignments`, fanout, declared by each service, with one exclusive, auto-delete queue per instance.
- **Wolverine reply queues**: `wolverine.response.<id>`.
- **The old per-event exchanges** (`Identity.Contracts.TenantCreated` and the like): no longer declared. They stay on the existing dev broker until the reset planned after 026.
