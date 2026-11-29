# Feature Specification: Messaging Topology

**Feature Branch**: `025-messaging-topology`

**Created**: 2026-11-28

**Status**: Draft

**Input**: User description: "Split from the original 025 product-local-users on 2026-11-28, as its own feature merged before Product's local users (now 026). It covers: one topic exchange per service that publishes integration events, with each event's explicit, versioned message identity as the routing key; explicit message identities in the contracts packages (Identity.Contracts new version); consumers bind one durable queue per service to the exact keys they handle; commands go straight to the target service's queue and internal broadcasts keep their own route; a one-off topology step loads exchanges, queues and bindings before services start, without touching users; messages with no handler go to the dead-letter queue; the package-feed restore also restores pinned Contracts packages from their tags. Owner decisions are in project memory (messaging-topology), made after checking the Wolverine and RabbitMQ docs."

## User Scenarios & Testing *(mandatory)*

The users are the developers and the owner. Today each Identity event has its own exchange, nothing is set up on the broker before services start, and messages published before a consumer's queue exists are lost. Up to six services will publish events, and every service will consume Identity's. This feature fixes the broker layout and the start-up order before the first consumer (Product, 026) arrives.

### User Story 1 - One exchange per publishing service (Priority: P1)

Identity publishes all its integration events to one topic exchange of its own. Each event's routing key is its explicit, versioned message identity, so a consumer binds exactly the events it wants, and a new event needs no new exchange.

**Why this priority**: It is the layout every later publisher and consumer follows; changing it later means migrating live queues.

**Independent Test**: Start the stack and list the broker's exchanges: Identity has one topic exchange and no per-event exchanges. In a test, bind a queue to one routing key, create a tenant, and receive only the tenant-created message.

**Acceptance Scenarios**:

1. **Given** Identity publishes a tenant-created, user-registered or user-disabled message, **When** it leaves Identity, **Then** it goes to Identity's topic exchange with that event's versioned identity as the routing key.
2. **Given** a queue bound to one event's key, **When** Identity publishes all three kinds, **Then** the queue receives only that event.
3. **Given** a consumer receives the message, **When** it picks a handler, **Then** it matches on the explicit identity, not on a type name.
4. **Given** a message type has no explicit identity, **When** it is configured for publishing, **Then** the service refuses to start or a test fails.

---

### User Story 2 - Queues exist before any service starts (Priority: P1)

A one-off infrastructure step creates the exchanges, the consumers' queues and their bindings from a topology file after the broker is healthy and before any service starts. Services wait for it. Running it again adds only what is missing and never touches users or passwords.

**Why this priority**: Without it, messages published before a consumer's queue exists (such as Identity's demo seed) are lost, whatever order services start in.

**Independent Test**: On a fresh stack, the step finishes before Identity starts, and every exchange, queue and binding in the file exists on the broker. Run it again on the running broker: nothing changes, and the dev broker user still works.

**Acceptance Scenarios**:

1. **Given** a fresh stack, **When** the infrastructure starts, **Then** the topology step runs after the broker is healthy and the services start only after it finished successfully.
2. **Given** the step fails, **When** the stack starts, **Then** no service starts and the failure is visible.
3. **Given** the step runs on a broker that already has the objects, **When** it finishes, **Then** nothing existing is changed or removed, and users and credentials are untouched.
4. **Given** a queue bound by the file and a publisher that starts before the queue's consumer, **When** the publisher sends, **Then** the message waits in the queue until the consumer reads it.
5. **Given** the topology file and what a service declares in code disagree (a missing binding, a different exchange type or queue setting), **When** CI runs, **Then** a check fails.
6. **Given** the end-to-end stack, **When** it runs, **Then** it uses the same topology step and still leaves nothing behind.

---

### User Story 3 - Unroutable and unknown messages are kept (Priority: P2)

A message a service receives but has no handler for is moved to the dead-letter queue instead of being discarded.

**Why this priority**: With exact bindings this should never happen; when it does, it is a configuration mistake that must be visible, matching the owner's rule that invalid messages are dead-lettered.

**Independent Test**: Send a service a message type it has no handler for: it appears in the dead-letter queue.

**Acceptance Scenarios**:

1. **Given** a service receives a message with no handler, **When** it is processed, **Then** it is moved to the dead-letter queue.

---

### User Story 4 - Builds get every pinned shared package (Priority: P2)

CI, image builds and the end-to-end run restore each pinned contracts package from its own tag, as they already do for BuildingBlocks.

**Why this priority**: Product (026) will pin `Identity.Contracts`; without this its CI and image build cannot restore it.

**Independent Test**: In a service that pins `Identity.Contracts`, run the feed restore on an empty feed: the pinned version is packed from its tag. A pin with no matching tag fails with a clear message.

**Acceptance Scenarios**:

1. **Given** a service pins a contracts package version, **When** the feed is restored, **Then** that version is packed from its tag into the feed.
2. **Given** the pinned version has no tag, **When** the feed is restored, **Then** it fails naming the missing tag.
3. **Given** a service pins only BuildingBlocks, **When** the feed is restored, **Then** it behaves as today.

---

### Edge Cases

- **Commands (Order's saga, later)**: sent straight to the target service's queue, not through an event exchange. Nothing uses them yet; the rule is recorded so the layout is complete.
- **Internal broadcasts**: the permission cache refresh keeps its per-service fanout with a temporary queue per instance. Those queues are not in the topology file.
- **The old per-event exchanges on the dev broker**: nothing publishes to them any more; they disappear at the dev reset planned after 026.
- **Deployed environments**: services are deployed together once and then upgraded; queues and waiting messages survive upgrades. No backfill is built.
- **Wire names change**: the new identities replace the type-name identities. No service consumes Identity's events yet, so nothing breaks.
- **Single-node brokers**: dev and test use durable classic queues; quorum queues are for a later production cluster.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Each service that publishes integration events MUST publish them to one topic exchange of its own, named after the service, with each event's explicit, versioned message identity as the routing key (for example `identity.tenant-created.v1`).
- **FR-002**: Every integration message in a contracts package MUST carry an explicit, versioned message identity, and consumers MUST match handlers on it. A message configured for publishing without one MUST be rejected at start-up or by a test.
- **FR-003**: Identity MUST be moved to this layout, with a new `Identity.Contracts` version carrying the identities. No per-event exchanges are declared any more.
- **FR-004**: A consuming service MUST have one durable queue named after the service, bound only to the exact routing keys it handles, with no wildcards. The shared helpers MUST make this the only way to subscribe.
- **FR-005**: Commands MUST be sent straight to the target service's queue, and internal broadcasts MUST keep their own per-service route, separate from integration events.
- **FR-006**: A topology file MUST list the integration exchanges, the consumers' queues and their bindings. A one-off step MUST load it into the broker after the broker is healthy, adding only what is missing and never touching users or credentials; every service that uses the broker MUST wait for it to finish successfully. The dev stack and the end-to-end stack MUST both use it.
- **FR-007**: A check in CI MUST fail when the topology file and what the services declare disagree.
- **FR-008**: A message with no handler MUST be moved to the dead-letter queue.
- **FR-009**: The package-feed restore used by CI, image builds and the end-to-end run MUST restore each pinned `*.Contracts` package from its own tag, and fail clearly when the tag is missing.
- **FR-010**: The shared publish and subscribe helpers MUST ship in a new BuildingBlocks version, and Identity and Product MUST pin it.
- **FR-011**: Durable classic queues MUST be used on single-node brokers.

### Key Entities

- **Integration exchange**: one per publishing service, of topic type, owned by that service.
- **Message identity**: a contract's explicit, versioned name on the wire, also its routing key.
- **Service queue**: one durable queue per consuming service, bound to exact keys.
- **Topology file**: the declared exchanges, queues and bindings, loaded before services start.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: The broker holds exactly one integration exchange per publishing service (one today, Identity), and adding a new event to a service adds no exchange.
- **SC-002**: On a fresh stack, 100% of messages sent to a queue declared in the topology file are kept, whichever service starts first.
- **SC-003**: Re-running the topology step on a running broker changes nothing and leaves the broker users working.
- **SC-004**: A disagreement between the topology file and the code fails CI every time.
- **SC-005**: A service whose only shared pins are BuildingBlocks and contracts packages builds from an empty feed in CI.
- **SC-006**: The existing Identity, Product, gateway, backoffice, storefront and end-to-end checks still pass.

## Assumptions

- Identity has no consumers yet, so changing its wire names is safe; `identity-contracts/v0.1.0` stays as it is, and a new version adds the identities.
- The broker runs the pinned RabbitMQ image with the management plugin, which the step uses.
- Every service still uses the same broker user; per-service users with publish limits come later.
- Product's queue and its bindings to Identity's events are added in 026, together with its handlers.
- The owner resets the dev stack once after 026, which also removes the old per-event exchanges.
