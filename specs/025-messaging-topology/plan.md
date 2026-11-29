# Implementation Plan: Messaging Topology

**Branch**: `025-messaging-topology` | **Date**: 2026-11-28 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/025-messaging-topology/spec.md`

## Summary

Five changes make the broker layout explicit before the first consumer, Product in 026, arrives:

- **BuildingBlocks 0.6.0**:
  - **Publishing**: `PublishEvent<T>` sends to the service's own topic exchange `<service>.events`, with the message identity as the routing key.
  - **Subscribing**: `SubscribeToEvent<T>` binds the service queue to the publisher's exchange with that exact key.
  - **Checks**: both refuse a type without a valid identity of the expected owner.
  - **Unknown messages**: these are dead-lettered.
- **Identity.Contracts 0.2.0**: explicit `[MessageIdentity]` on its three events (`identity.tenant-created.v1`, `identity.user-registered.v1`, `identity.user-disabled.v1`). Identity re-pins BuildingBlocks 0.6.0, and Product re-pins it too.
- **Topology step**:
  - **The step**: a one-off `rabbitmq-topology` compose service that loads `deploy/infra/rabbitmq/topology.json` through the management API after the broker is healthy, using the pinned RabbitMQ image's own `rabbitmqadmin`.
  - **Who waits**: services wait for it to finish successfully.
  - **Why not at broker boot**: a boot-time import was rejected, because the broker then skips the default user (research R4).
- **Drift check**: `scripts/check-topology.ps1` compares the broker with the file after the stack is up, in the deploy smoke job and in `e2e.ps1`. A settings mismatch already stops the service at startup (research R6).
- **Feed restore**: `restore-feed.ps1` also restores pinned `*.Contracts` packages from their own tags, with a CI check that uses the existing `identity-contracts/v0.1.0` tag.

## Technical Context

**Language/Version**: C# 14 / .NET 10, PowerShell 7 scripts, Docker Compose YAML

**Primary Dependencies**:
- WolverineFx and WolverineFx.RabbitMQ 6.65.1
- RabbitMQ 4.4.1 (`rabbitmq:4.4.1-management-alpine`, with `rabbitmqadmin` 2.35.0 bundled)
- BuildingBlocks 0.6.0 (new)

**Storage**: none new. The broker layout is declared in `deploy/infra/rabbitmq/topology.json`.

**Testing**:
- **xUnit v3 with Testcontainers** (Postgres, RabbitMQ) in `BuildingBlocks.Messaging.Tests`: routing, identity checks, publisher-before-consumer, dead-lettering.
- **Identity tests**: the contracts identities, and the exchanges Identity declares.
- **Drift check**: the topology check script in the deploy smoke job and in e2e.
- **Feed restore**: the restore check in the `building-blocks` workflow.

**Target Platform**: Linux containers; Windows and Linux hosts for the scripts.

**Project Type**: shared package change, service configuration changes, infrastructure and scripts.

**Performance Goals**: the topology step adds at most a few seconds to a cold start; no change at runtime.

**Constraints**:
- constitution II (identities in contracts, versioned packages), IV (outbox and inbox unchanged), VII (tests isolated) and VIII (pinned images only, no new image)
- the step never touches users

**Scale/Scope**:
- BuildingBlocks: 2 files and their tests
- Identity: the contracts project (3 records, csproj, a test), package pins, Program unchanged except the re-pin, and its tests
- Product: the re-pin only
- `deploy/infra/compose.yaml`, the topology file, and both services' compose `depends_on`
- 2 scripts (one new)
- 3 workflows: building-blocks, deploy, and e2e paths

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable | ✅ | Each service still builds from its own folder. The topology file lives in `deploy/` with the rest of the shared infrastructure, like the broker itself. Adding a consumer later edits the file and that service only |
| II. Shared code via packages | ✅ | The routing helpers ship as BuildingBlocks 0.6.0 by tag. Contracts get explicit Wolverine identities, which the principle requires and the current contracts lack. Changing the wire names is not a breaking change in practice: there are no consumers yet (spec assumption) |
| III. Handlers hold logic | ✅ | No handler changes |
| IV. Transactions and messaging | ✅ | Outbox and inbox unchanged. Unknown messages are dead-lettered, not lost |
| V. Multi-tenancy | ✅ | The tenant header is unchanged |
| VI. Authorization | ✅ | Permission invalidation keeps its per-instance buffered queues, unchanged |
| VII. Tests isolated | ✅ | Tests use Testcontainers. The drift check runs against the dev project only when run by hand; CI and e2e run it in their own projects. The e2e cleanup check is unchanged |
| VIII. Docker | ✅ | The step uses `${RABBITMQ_IMAGE}`, so no new image or pin |
| IX, X | ✅ | No comments, no attribution |
| Architecture: "explicit routing per integration event" | ✅ | Exact binding keys per event; wildcards can't be expressed |

**Gate: PASS.** **Post-design re-check**: PASS.

## Project Structure

### Documentation

```text
specs/025-messaging-topology/
├── plan.md, research.md, data-model.md, quickstart.md
├── contracts/messaging.md, contracts/topology.md, contracts/scripts.md
└── tasks.md
```

### Source Code

```text
src/building-blocks/BuildingBlocks.Messaging/
├── RoutingExtensions.cs         topic exchange per service, exact bindings, identity checks
└── MessagingExtensions.cs       UnknownMessageBehavior.DeadLetterQueue
src/building-blocks/BuildingBlocks.Messaging.Tests/
├── RoutingTests.cs              updated: <service>.events, exact keys, no per-type exchange
├── IdentityRuleTests.cs         new: missing or foreign identity refused
├── PreDeclaredQueueTests.cs     new: queue and binding declared first, publisher before consumer
└── UnknownMessageTests.cs       new: no handler → dead-letter queue
(InboxTests and HttpScenario adjusted for the new exchange name)

src/services/identity/
├── Directory.Packages.props     BuildingBlocks 0.6.0, WolverineFx 6.65.1
├── Identity.Contracts/          [MessageIdentity] on 3 records, WolverineFx reference
└── Identity.Tests/              ContractsIdentityTests, exchange declaration test
src/services/product/Directory.Packages.props   BuildingBlocks 0.6.0
src/services/{identity,product}/compose.yaml    depends_on rabbitmq-topology

deploy/infra/compose.yaml                       rabbitmq-topology service
deploy/infra/rabbitmq/topology.json             new
scripts/check-topology.ps1                      new
scripts/restore-feed.ps1                        contracts pins, -PackagesProps
scripts/e2e.ps1                                 runs the topology check
.github/workflows/building-blocks.yml           restore check for contracts
.github/workflows/deploy.yml                    topology check; check-topology.ps1 and restore-feed.ps1 paths (deploy/** already covered)
.github/workflows/e2e.yml                       check-topology.ps1 path
src/services/identity/Identity.Tests/ContractsPackageTests.cs   allows the Wolverine reference (research R2)
```

**Structure Decision**: the layout rules live in BuildingBlocks; the declared layout lives next to the broker in `deploy/infra/`.

## Complexity Tracking

No deviations. The generated Wolverine code is regenerated for Identity and Product if the routing change alters it, and the codegen guard covers it.
