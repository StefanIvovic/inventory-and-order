# Contract: messaging changes (026)

## BuildingBlocks.Messaging 0.7.0

**Change**: `UseBuildingBlocksMessaging(settings)` also sets per-service dead-lettering, as `CustomizeDeadLetterQueueing(new DeadLetterQueue($"{settings.ServiceName}.dead-letters"))`:
- **Service queue**: it points at `<service>.dead-letters`.
- **Per-instance queues**: they point there too.
- **Unknown messages**: these end up there as well, because 025's dead-letter setting for them is kept.
- **Created objects**: Wolverine creates the fanout exchange, the classic queue and the binding, all named `<service>.dead-letters`.

Nothing else changes.

## Product's subscriptions

| Identity event | Product's handler | Effect |
|---|---|---|
| `identity.tenant-created.v1` | `TenantCreatedHandler` | ensures the admin's local user exists as staff, and ensures the `product.administrator` assignment; returns `PermissionAssignmentsChanged` when it added the assignment |
| `identity.user-registered.v1` | `UserRegisteredHandler` | creates or completes the local user, with its type and email |
| `identity.user-disabled.v1` | `UserDisabledHandler` | creates or marks the local user disabled; always returns `PermissionAssignmentsChanged` |

**Every handler**:
- refuses a payload whose `TenantId` differs from the envelope's tenant, by throwing, so the message is retried and then dead-lettered;
- is retried on `DbUpdateException` with cooldowns of 50 ms, 250 ms and 1 s.

## Topology file

See [data-model.md](../data-model.md) "Broker objects". `scripts/check-topology.ps1` must report "Topology matches." on a fresh stack.
