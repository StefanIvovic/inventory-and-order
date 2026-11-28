# Research: Messaging Topology

All findings were checked on 2026-11-28 against the docs and with throwaway spikes. The spikes ran in the job scratch folder and in containers separate from the dev stack, and were removed afterwards. Versions: WolverineFx 6.65.1, `rabbitmq:4.4.1-management-alpine` (from `deploy/versions.env`), Docker Compose 5.5.1.

## R1. One topic exchange per publishing service

- **Decision**:
  - **Exchange**: each publishing service publishes its integration events to `<service>.events`, a durable topic exchange.
  - **Routing key**: the event's message identity, in the form `<service>.<event-name>.v<N>`, for example `identity.tenant-created.v1`.
  - **Consumers**: they bind their queue to exact keys.
  - **Who publishes**: the first segment of the identity names the publishing service. `PublishEvent<T>` refuses a type whose first segment is not the service's own name. `SubscribeToEvent<T>` derives the publisher's exchange from it.
- **Rationale**:
  - **Layout**: one exchange per owner keeps the broker small and readable, about 6 exchanges for the planned services. A new event adds a routing key, not an exchange.
  - **Ownership**: exchange names tie each exchange to the service that owns it, which suits later per-service broker users.
  - **Versions**: the `.vN` suffix lets a consumer move to a new version by changing its binding.
- **Alternatives considered**:
  - **One fanout exchange per event (today)**: the number of exchanges grows with every event.
  - **One shared `integration` exchange**: fewer exchanges, but publishing could then only be restricted per routing key with topic permissions, not per exchange.
  - **One fanout exchange per service**: every consumer would receive every event and have to discard what it doesn't handle.
- **Sources**:
  - [Wolverine: RabbitMQ topics](https://wolverinefx.net/guide/messaging/transports/rabbitmq/topics.html)
  - [RabbitMQ: exchanges](https://www.rabbitmq.com/docs/exchanges)

## R2. `[MessageIdentity]` drives the wire name and the routing key

- **Finding (spike)**:
  - **Wire name**: `typeof(T).ToMessageTypeName()` returns `identity.tenant-created.v1` for a record marked `[MessageIdentity("identity.tenant-created.v1")]`. Without the attribute it returns the type's full name.
  - **Routing key**: Wolverine's `TopicRouting` uses `ToMessageTypeName()` when there is no `[Topic]` attribute (source: `TopicRouting.cs`).
  - **Spike publish**: a spike publish with `ToRabbitTopics("identity.events")` produced the binding key `identity.tenant-created.v1`.
- **Decision**:
  - **Contracts**: every contract record carries `[MessageIdentity("<service>.<event>.v<N>")]`, with the version inside the identity string. Wolverine's `Version` property only changes the content type, so it isn't used.
  - **Package**: the attribute lives in the `Wolverine` assembly, so `Identity.Contracts` takes a dependency on `WolverineFx` 6.65.1. Constitution II already asks for "an explicit Wolverine message identity" in contracts, and every consumer uses Wolverine anyway.
- **Alternative considered (spike)**: keeping the contracts dependency-free with a `const string MessageIdentity` on each record, registered through `WolverineOptions.RegisterMessageType(type, alias)`. It was rejected:
  - after registration, `ToMessageTypeName()` still returned the type name, so topic routing used `Contracts.Created` as the key, and the message missed the `identity.tenant-created.v1` binding;
  - the identity would also have to be registered by every consumer, not carried by the contract.
- **Consequence**: `Identity.Tests/ContractsPackageTests.ContractsReferenceOnlyTheBaseLibrary` (from 013) now allows exactly one non-base reference, `Wolverine`. This narrows the earlier "no dependencies" rule to what constitution II already requires.
- **Sources**:
  - [Wolverine: messages](https://wolverinefx.net/guide/messages.html)
  - Wolverine source: `src/Wolverine/Runtime/Routing/TopicRouting.cs`

## R3. Unknown messages go to the dead-letter queue

- **Finding (spike)**:
  - **Option**: `WolverineOptions.UnknownMessageBehavior` defaults to `LogOnly`, and `UnknownMessageBehavior.DeadLetterQueue` exists in 6.65.1.
  - **Docs**: Wolverine's docs say the dead-letter option moves the message to the listening endpoint's dead-letter mechanism. For RabbitMQ that is the native `wolverine-dead-letter-queue`.
- **Decision**: `UseBuildingBlocksMessaging` sets `UnknownMessageBehavior.DeadLetterQueue`. This matches the owner's earlier rule that invalid messages are dead-lettered.
- **Source**: [Wolverine: unknown messages](https://wolverinefx.net/guide/messaging/unknown.html)

## R4. Importing definitions at broker boot: rejected

- **Finding (spike)**: with `definitions.import_backend = local_filesystem` and `RABBITMQ_DEFAULT_USER`/`PASS` set:
  - the broker logged "Will not seed default virtual host and user: have definitions to load";
  - with a partial file (no vhost), the boot then failed with "Please create virtual host "/" prior to importing definitions."
- **Decision**: no boot-time import. Using it would mean putting the vhost, the user and a password hash into the file, duplicating `dev.env`, which is wrong for any real environment.
- **Source**: [RabbitMQ: definitions](https://www.rabbitmq.com/docs/definitions) ("If a blank (uninitialised) node imports a definition file, it will not create the default virtual host and user").

## R5. A runtime import through the management API

- **Finding (spike)**: the pinned image ships `rabbitmqadmin` 2.35.0, which uses the HTTP API. `rabbitmqadmin definitions import_into_vhost --file <f>` behaves as follows:
  - **Partial file**: a file with only exchanges, queues and bindings imports with exit 0.
  - **Repeat import**: importing the same file again exits 0 and changes nothing.
  - **Users**: the `dev` user and its tags are untouched.
  - **Conflicting queue settings**: a queue declared in the file with different settings than the existing one, for example `x-queue-type: quorum` against classic, also exits 0, and the existing queue keeps its settings. The import doesn't detect drift (see R7).
  - **Credentials**: `RABBITMQADMIN_USERNAME` and `RABBITMQADMIN_PASSWORD` can be passed as environment variables, so they don't appear on the command line.
- **Decision**: a one-off compose service `rabbitmq-topology` runs the import:
  - **Image**: `${RABBITMQ_IMAGE}`, so no new image and the image-pin check is unaffected.
  - **Profile**: `infra`.
  - **Order**: it depends on `rabbitmq` being healthy and retries the import for up to 60 seconds, because the broker's ping check can pass before the HTTP API answers.
  - **Restart policy**: `restart: "no"`.
- **Source**: [RabbitMQ: definitions](https://www.rabbitmq.com/docs/definitions) ("The definitions in the file will not overwrite anything already in the broker").

## R6. The topology file must match what Wolverine declares

- **Finding (spike)**: for `ListenToRabbitQueue("product")` and a topic exchange, Wolverine 6.65.1 declares:
  - **Exchange**: `identity.events`, type `topic`, durable, not auto-delete, no arguments.
  - **Queue**: `product`, classic, durable, not exclusive, not auto-delete, with arguments `x-dead-letter-exchange = wolverine-dead-letter-queue` and `x-queue-type = classic`.
  - **Dead-letter objects**: the `wolverine-dead-letter-queue` fanout exchange and queue, bound together.
- **Finding (spike)**: when the file created `product` without those arguments, the Wolverine host refused to start:
  - **Broker error**: `PRECONDITION_FAILED - inequivalent arg 'x-dead-letter-exchange' for queue 'product'`.
  - **Wolverine's message**: it names the argument and suggests fixes.
- **Decision**: the topology file declares service queues with exactly those arguments, and includes the dead-letter exchange, queue and binding. A settings mismatch then stops the service at startup, which CI's smoke start and the end-to-end run catch.
- **Source**: [RabbitMQ: queues, property equivalence](https://www.rabbitmq.com/docs/queues) (406 `PRECONDITION_FAILED`)

## R7. Detecting drift between the file and the code

- **Problem**: settings mismatches fail at startup (R6). An object a service declares but the file lacks causes no error, because Wolverine's auto-provisioning simply creates it. That's the "binding added in code, forgotten in the file" case, and it would bring the seed race back.
- **Decision**: a script `scripts/check-topology.ps1` runs against a started stack:
  1. **Export**: it exports the broker's definitions with `rabbitmqadmin definitions export_from_vhost --stdout`, inside the `rabbitmq` container.
  2. **Compare**: it compares the durable exchanges, queues (with their arguments) and bindings to the file, in both directions.
  3. **Ignore**:
     - Wolverine's reply queues (`wolverine.response.*`);
     - exclusive or auto-delete queues;
     - the internal `*.permission-assignments` exchanges and their bindings;
     - the default exchange's implicit bindings;
     - the built-in `amq.*` exchanges.

  It runs in the `deploy` workflow's smoke job after `dev.ps1 up`, and in `e2e.ps1` after the stack is up.
- **Alternative considered**: setting `ExternallyOwned()` on every Wolverine object so services never declare anything. It was rejected because tests with Testcontainers would then need the file loaded too, and the internal per-instance queues still have to be declared by code.

## R8. Compose `--wait` and a one-off step

- **Finding (spike)**:
  - **Success**: `docker compose up --detach --wait` with a one-off service that exits 0 and a dependent service using `condition: service_completed_successfully` succeeds, and the dependent starts after it.
  - **Failure**: when the one-off exits non-zero, compose reports `service "once" didn't complete successfully: exit 3` and doesn't start the dependent.
- **Decision**:
  - **Dependencies**: `identity-api` and `product-api` depend on `rabbitmq-topology` with `service_completed_successfully`, in addition to `rabbitmq` being healthy.
  - **Scripts**: `dev.ps1` and `e2e.ps1` need no change to how they call compose.

## R9. Restoring contracts packages from their tags

- **Decision**: `scripts/restore-feed.ps1 -Service <s>` keeps its BuildingBlocks behaviour and also handles every pin whose id ends in `.Contracts`:
  1. **Service**: the id `<Name>.Contracts` maps to the folder `src/services/<name>/`.
  2. **Tag**: the tag prefix is that folder's `MinVerTagPrefix` (for Identity, `identity-contracts/v`). The tag must exist, and the version must be `x.y.z`.
  3. **Pack**: the script adds a temporary worktree at that tag and packs only `<Name>.Contracts.csproj` into the feed. A full `pack.ps1` run would also pack BuildingBlocks at that commit.
  4. **Check**: the package must then be in the feed. A missing tag fails, naming the tag.
- **Rationale**: it mirrors the BuildingBlocks restore (decided in 011). Product (026) is the first service to pin a contracts package.

## R10. Versions and releases

- **BuildingBlocks 0.6.0**:
  - **What changes**: `PublishEvent`, `SubscribeToEvent` and `ListenToServiceQueue` change behaviour (topic exchange, exact keys, identity checks), and unknown messages are dead-lettered.
  - **Version number**: it is a breaking change to the routing helpers; before 1.0 that is a MINOR bump.
  - **Pins**: Identity moves from 0.4.1 to 0.6.0, and Product from 0.5.0 to 0.6.0.
- **Identity.Contracts 0.2.0**: identities are added to the three records. The record shapes don't change.
- **Tags**: `building-blocks/v0.6.0` must be pushed before the PR's CI can restore the feed. `identity-contracts/v0.2.0` goes on the merge commit after the merge, so 026 can pin it. Both pushes wait for the owner's approval.

## R11. Queue type

- **Decision**: durable classic queues, Wolverine's default.
- **Rationale**: RabbitMQ recommends quorum queues for replicated workloads on a 3-node cluster; they aren't a fit for single-node dev or test brokers. Quorum queues come with a production cluster later.
- **Sources**:
  - [RabbitMQ: queues](https://www.rabbitmq.com/docs/queues)
  - [RabbitMQ: quorum queues](https://www.rabbitmq.com/docs/quorum-queues)

## R12. Commands and internal broadcasts

- **Decision**: commands, which arrive later with Order's saga, are sent straight to the target service's queue. This feature only records the rule; no command helper is built, since nothing sends commands yet.
- **Internal broadcasts**: the permission cache refresh stays on its per-service fanout, with exclusive, auto-delete queues per instance. It isn't in the topology file, and the drift check ignores it (R7).

## R14. Test isolation under the ownership rule

- **Problem**: `PublishEvent<T>` requires the identity's first segment to equal the service name. The BuildingBlocks messaging tests start hosts with unique names (`pub-1a2b3c4d`) and publish `test.*` identities, so they would all be refused.
- **Decision**:
  - **Publishers**: publisher hosts in these tests use the service name `test`.
  - **Subscribers**: they keep unique names, so each test still has its own queue and its own exact bindings.
  - **Why it's safe**: every test in `BuildingBlocks.Messaging.Tests` is in the `sequential-messaging` collection, so there is never more than one `test` publisher at a time. Durable queues left behind by earlier tests receive copies, but nothing reads them, and the container is thrown away after the run.
- **Alternative considered**: Wolverine's `PrefixIdentifiers` per test. It was rejected because it isn't needed while the collection is sequential, and it would also rename the dead-letter objects the unknown-message test checks.

## R15. Findings from implementing

- **Export format**: `rabbitmqadmin definitions export_from_vhost` omits the `internal` field on exchanges, so the topology file and the drift check leave it out as well.
- **The long-lived dev broker**: it still has the three `Identity.Contracts.*` fanout exchanges. On it, `check-topology.ps1` reports exactly those three as `not in topology.json` and nothing else. A fresh broker (e2e, CI) reports "Topology matches." The reset after 026 removes them.
- **`HttpScenario`'s queue**: its auditor host is both a publisher (so it must be named `test`) and a subscriber, so its queue `test` survives between tests and keeps collecting events published by other tests. The scenario deletes that queue before it starts.
- **Generated code**: Identity's and Product's Wolverine code didn't change. `codegen -Check` is clean for both.
- **Packing**: the first `pack.ps1` run after tagging `building-blocks/v0.6.0` left the 0.6.0 packages out of the feed, and a second run added them. The first run's output was filtered, so its cause wasn't seen. Check the feed after packing.
- **Throwaway compose projects**: `COMPOSE_PROFILES='*'` also enables the Playwright service, whose image variable is only set by `e2e.ps1`. Tear such projects down with `infra,apps` instead.
- **Failing step (spec US2 scenario 2)**: confirmed in a throwaway project. With an invalid topology file, the step exits 1, compose reports `service "rabbitmq-topology" didn't complete successfully: exit 1`, and `identity-api` stays `created` and never starts.
- **Results**:
  - BuildingBlocks: 289 tests pass;
  - Identity: 237 pass;
  - Product: 23 pass;
  - gateway: 113 pass;
  - e2e: 5 specs pass, with the topology check passing and the cleanup check clean.

## R13. Publishing permissions per service: deferred

- **Finding**: RabbitMQ can limit, per user, which exchanges a user may publish to, and with topic permissions also which routing keys. Topic permissions are opt-in.
- **Decision**: out of scope for now, because every service shares one broker user. One exchange per publisher keeps a later per-exchange write permission simple.
- **Source**: [RabbitMQ: access control](https://www.rabbitmq.com/docs/access-control)
