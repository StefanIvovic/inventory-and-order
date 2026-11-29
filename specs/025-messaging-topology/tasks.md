# Tasks: Messaging Topology

**Input**: Design documents from `specs/025-messaging-topology/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/messaging.md, contracts/topology.md, contracts/scripts.md, quickstart.md

**Tests**: Included. Write each test first and see it fail.

**Global rules**:
- No comments.
- Never reset the dev stack (CI's own reset is fine).
- Spikes and scratch files go to the job scratch folder only.
- Run service tests after a rebuild.

---

## Phase 1: Foundational (BuildingBlocks 0.6.0)

- [X] T001 Routing tests first in `src/building-blocks/BuildingBlocks.Messaging.Tests/`, per contracts/messaging.md:
  - `RoutingTests.cs` updated:
    - a published event reaches only the subscribers bound to its identity, through `test.events`
    - the wire type is the identity
    - `test.events` is a topic exchange
    - no exchange named after the identity exists any more
  - `IdentityRuleTests.cs` (new): `PublishEvent` and `SubscribeToEvent` throw at configuration time for:
    - a type without `[MessageIdentity]`
    - an identity that breaks the format in data-model.md "Message identity"
    - `PublishEvent` only: an identity whose first segment is not the service name
  - `PreDeclaredQueueTests.cs` (new), per spec US2 scenario 4 and research.md R6:
    1. declare the subscriber's queue (Wolverine's arguments) and its binding first, through `RabbitMQ.Client`
    2. start only the publisher and publish
    3. then start the subscriber: it receives the message, and its start-up succeeds against the pre-declared queue
  - `UnknownMessageTests.cs` (new): a message with no handler arriving on a service queue ends up in `wolverine-dead-letter-queue`
  - adjust `InboxTests.cs` and `HttpScenario.cs` for the new exchange name (`RoutingExtensions.IdentityOf` is no longer an exchange name)

  Test isolation (research.md R14):
  - **Publishers**: the ownership rule means a host that publishes `test.*` identities must have the service name `test`, so publisher hosts use `test` instead of `UniqueName`.
  - **Subscribers**: they keep unique names, so each test still gets its own queue.
  - **Why it's safe**: every test here is in the `sequential-messaging` collection, so no two publishers run at once. A subscriber's new queue only sees messages published after it was bound.

  See the tests fail
- [X] T002 Implement per contracts/messaging.md and research.md R1–R3:
  - **`RoutingExtensions.cs`**:
    - the identity check
    - `PublishEvent` to `<service>.events` by topic
    - `SubscribeToEvent` binding the exact key on `<publisher>.events`
  - **`MessagingExtensions.cs`**: `UnknownMessageBehavior.DeadLetterQueue`

  T001 green and the whole BuildingBlocks suite green. `PermissionInvalidationTests` must pass unchanged, which shows the internal route is untouched (FR-005). Then `./scripts/pack.ps1`, so the feed holds 0.6.0 locally. The tag is pushed in T014

---

## Phase 2: User Story 1 - One exchange per publishing service (P1) 🎯 MVP

**Independent Test**: spec.md US1.

- [X] T003 [US1] Tests first in `src/services/identity/Identity.Tests/`:
  - `ContractsIdentityTests.cs` (new), per contracts/messaging.md "Contracts packages":
    - every public record in `Identity.Contracts` has an identity matching data-model.md "Message identity" and starting with `identity.`
    - the identities are unique
    - the three expected identities are exactly those in data-model.md
  - an exchange test (new, next to `Events/OutboxTests.cs`): after start, `identity.events` exists as a topic exchange on the fixture's broker, and a passive declare of `Identity.Contracts.TenantCreated` fails, because nothing in the suite declares the old exchanges any more
  - **`ContractsPackageTests.ContractsReferenceOnlyTheBaseLibrary`** changes, per research.md R2: besides `netstandard` and `System.*`, the only allowed reference is `Wolverine`, for `[MessageIdentity]`. `ContractsHoldExactlyTheThreeEvents` is unchanged.

  See them fail
- [X] T004 [US1] Implement:
  - **`src/services/identity/Directory.Packages.props`**: BuildingBlocks 0.6.0, plus `WolverineFx` 6.65.1
  - **`Identity.Contracts/Identity.Contracts.csproj`**: references `WolverineFx`
  - **`TenantCreated.cs`, `UserRegistered.cs`, `UserDisabled.cs`**: `[MessageIdentity]` per data-model.md

  `Program.cs` keeps its three `PublishEvent` calls. Run `./scripts/codegen.ps1 identity` and commit any change to the generated code (`-Check` passes). The Identity suite is green, including `ContractsPackageTests`
- [X] T005 [P] [US1] Product re-pin: `src/services/product/Directory.Packages.props` to BuildingBlocks 0.6.0, then `./scripts/codegen.ps1 product -Check`, regenerating if needed. The Product suite is green

---

## Phase 3: User Story 2 - Queues exist before any service starts (P1)

**Independent Test**: spec.md US2.

- [X] T006 [US2] `deploy/infra/rabbitmq/topology.json` per data-model.md "Topology file":
  - **Exchanges**: `identity.events`, plus the dead-letter exchange
  - **Queues**: the dead-letter queue
  - **Bindings**: the dead-letter binding

  Field values exactly as research.md R6
- [X] T007 [US2] `rabbitmq-topology` service in `deploy/infra/compose.yaml`, per contracts/topology.md. Add `rabbitmq-topology: condition: service_completed_successfully` to `depends_on` of:
  - `identity-api` in `src/services/identity/compose.yaml`
  - `product-api` in `src/services/product/compose.yaml`

  Check `docker compose -f deploy/compose.yaml config` and `tools/RepoChecks images`
- [X] T008 [US2] `scripts/check-topology.ps1` per contracts/topology.md and research.md R7. Verify it against the dev stack after `./scripts/dev.ps1 up -Profile infra,apps` (never reset):
  - it passes;
  - it fails when an entry is removed from a scratch copy passed with `-File`;
  - it fails when an extra exchange is added to that copy.
- [X] T009 [US2] Wire the check:
  - **`scripts/e2e.ps1`**: run `check-topology.ps1 -Project e2e-test` after the stack is up and before Playwright; a failure still runs the teardown
  - **`.github/workflows/deploy.yml`**:
    - a step after `dev.ps1 up` runs the check;
    - add `scripts/check-topology.ps1` and `scripts/restore-feed.ps1` to both path lists
  - **`.github/workflows/e2e.yml`**: add `scripts/check-topology.ps1` to the paths

---

## Phase 4: User Story 3 - Unroutable and unknown messages are kept (P2)

**Independent Test**: spec.md US3.

- [X] T010 [US3] Covered by T001's `UnknownMessageTests.cs` and T002's setting. Confirm on the dev stack: Identity's start-up log shows no error, and `wolverine-dead-letter-queue` exists, as declared by the topology file and by Wolverine

---

## Phase 5: User Story 4 - Builds get every pinned shared package (P2)

**Independent Test**: spec.md US4.

- [X] T011 [US4] `scripts/restore-feed.ps1` per contracts/scripts.md and research.md R9: handle contracts pins, and add `-PackagesProps`. Verify locally with scratch props in the job scratch folder:
  - `Identity.Contracts` 0.1.0 into an empty feed: the package appears;
  - 9.9.9 fails naming `identity-contracts/v9.9.9`;
  - `-Service identity` and `-Service product` without `-PackagesProps` behave as before.

  The pack in the tag's worktree restores with that service's own `nuget.config`. If it needs the local feed, pass the target feed as the package source, as the BuildingBlocks restore does.
- [X] T012 [US4] `.github/workflows/building-blocks.yml`: the restore check step from contracts/scripts.md "Test seam and CI check", writing its props and feed under `$RUNNER_TEMP`

---

## Phase 6: Polish

- [X] T013 Rebuild and verify:
  - `dotnet test` for BuildingBlocks, Identity, Product and the gateway
  - `scripts/check-analyzers.ps1`
  - `./scripts/dev.ps1 up -Profile infra,apps` (never reset), then quickstart.md sections 2–3
  - `./scripts/e2e.ps1`: all specs pass, the topology check passes, and the cleanup check is clean
  - spec US2 scenario 2, a failing step stops the services:
    1. in a throwaway compose project (`-p topology-check`), mount a scratch topology file with invalid JSON through an override file in the job scratch folder, then run `up --wait` for `identity-api`;
    2. the step must exit non-zero, compose must report it, and `identity-api` must not start;
    3. then `down -v --remove-orphans` that project and run the cleanup check.

  Check new files for comments
- [ ] T014 Record findings in research.md. Commit in chunks:
  1. docs
  2. BuildingBlocks
  3. Identity and its contracts
  4. Product re-pin
  5. topology file, step and compose
  6. scripts and workflows

  After the owner confirms:
  1. push the tag `building-blocks/v0.6.0` first, so the PR's CI can restore the feed;
  2. push the branch, open the PR and watch CI;
  3. tag `identity-contracts/v0.2.0` on the merge commit after merge, also with the owner's approval, so 026 can pin it.

---

## Dependencies

- T001 → T002 → everything else (Identity and Product need the 0.6.0 packages).
- US1: T003 → T004. T005 can run alongside T003 and T004.
- US2: T006 → T007 → T008 → T009. T007 needs T004 so the stack runs on 0.6.0.
- US3 (T010) needs T002 and T007.
- US4 (T011–T012) is independent of US1–US3 and can run any time after Phase 1, or even before it.
- Polish comes last.

## Parallel Examples

- T005 (Product re-pin) alongside T003 and T004 (Identity).
- T011 and T012 (feed restore) alongside Phase 3.

## Implementation Strategy

The MVP is BuildingBlocks 0.6.0 plus US1, which gives Identity the new layout. US2 adds the ordered topology and the drift check. US3 and US4 are small and close the remaining gaps. Everything ships in one PR. Product's queue and bindings are added in 026.
