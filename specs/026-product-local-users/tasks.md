# Tasks: Product Local Users and Roles

**Input**: Design documents from `specs/026-product-local-users/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/http.md, contracts/messaging.md, quickstart.md

**Tests**: Included. Write each test first and see it fail.

**Global rules**:
- No comments.
- Run tests after a rebuild.
- Spikes and scratch files go to the job scratch folder only.
- The dev stack is reset exactly once, in T015, which the owner approved on 2026-11-29. Never reset it anywhere else.
- Product paths are relative to `src/services/product/`.

---

## Phase 1: Foundational (BuildingBlocks 0.7.0, packages, topology)

- [ ] T001 Per-service dead letters, per research.md R1 and contracts/messaging.md. Tests first in `src/building-blocks/BuildingBlocks.Messaging.Tests/`:
  - `DeadLetterQueueTests.cs` (new): a listening host named `x` declares its queue with `x-dead-letter-exchange = x.dead-letters`, and the exchange `x.dead-letters` exists (check with an equivalent declare)
  - `UnknownMessageTests.cs`: the unknown message lands in `<subscriber>.dead-letters`
  - `PreDeclaredQueueTests.cs`: the pre-declared queue's `x-dead-letter-exchange` is `<queue>.dead-letters`

  See them fail, then set `CustomizeDeadLetterQueueing` in `UseBuildingBlocksMessaging` (`MessagingExtensions.cs`). The whole BuildingBlocks suite must be green
- [ ] T002 Commit the BuildingBlocks change, tag `building-blocks/v0.7.0` locally, run `./scripts/pack.ps1`, and check that the feed holds the 0.7.0 packages (025 found a pack run can miss them). The tag is pushed in T016
- [ ] T003 Re-pins:
  - **Identity**: `src/services/identity/Directory.Packages.props` to BuildingBlocks 0.7.0, then `codegen -Check`, and the Identity suite must be green
  - **Product**: `Directory.Packages.props` to BuildingBlocks 0.7.0, and add `Identity.Contracts` 0.2.0; reference it from `Product.Api/Product.Api.csproj`; run `./scripts/restore-feed.ps1 -Service product`, which must pack 0.2.0 from its tag
- [ ] T004 [P] `deploy/infra/rabbitmq/topology.json` per data-model.md "Broker objects":
  - **Remove**: `wolverine-dead-letter-queue`
  - **Add**: `identity.dead-letters` and `product.dead-letters`, the `product` queue, and its three bindings

  Field values as research.md R1 and R7

---

## Phase 2: User Story 2 - Product keeps an up-to-date list of the tenant's users (P1)

**Independent Test**: spec.md US2.

- [ ] T005 [US2] Tests first:
  - **`LocalUserTableTests.cs`**: implements data-model.md `LocalUser.TenantId`, `.UserId`, `.UserType`, `.Email` and `.IsDisabled`. It checks the key, the tenant filter, and that `ck_local_users_user_type` refuses an unknown type. It also checks the foreign key from `RoleAssignment` (TenantId, UserId) to `local_users`, which refuses an assignment for an unknown user.
  - **`LocalUserEventTests.cs`**, per research.md R3:
    - `UserRegistered` records type and email
    - `UserDisabled` marks the user disabled
    - every order of `TenantCreated`, `UserRegistered` and `UserDisabled` for one user ends in the same row, and with exactly one admin assignment when `TenantCreated` is among them
    - each message delivered twice gives the same result
    - 10 parallel deliveries of the three messages for one user end in the same state (exercises the retry)
    - a payload `TenantId` different from the envelope's tenant throws and changes nothing. In process, assert the exception; the dead-letter path is covered in T008

    Invoke through `IMessageBus.InvokeForTenantAsync`

  **Fixture changes in `ProductAppFixture.cs`**, so the new foreign key doesn't break the existing tests:
  - **New helpers**: `AddLocalUserAsync(tenant, user, type, disabled)`.
  - **`AssignAsync`**: it now first inserts a staff local user if missing (`ON CONFLICT DO NOTHING`), so `RolesTests`, `AuthenticationTests` and `RoleAssignmentTableTests` keep working.
  - **A raw assignment insert without a local user**: kept only for the foreign-key test.

  See the new tests fail
- [ ] T006 [US2] Implement:
  - `Persistence/LocalUser.cs`, with the domain methods from data-model.md
  - `ProductDbContext.cs`: `LocalUsers`, the check constraint, and the foreign key
  - the migration `LocalUsers` (`dotnet ef migrations add LocalUsers`)
  - `Features/LocalUsers/TenantCreatedHandler.cs`, `UserRegisteredHandler.cs`, `UserDisabledHandler.cs` (`MessageHandler<ProductDbContext>`, the tenant check from research.md R2)
  - `Program.cs`: the three `SubscribeToEvent` calls, `ListenToServiceQueue()`, and the `DbUpdateException` retry policy

  T005 must be green
- [ ] T007 [US2] Permissions follow the local user, per research.md R4. Tests first, in `RolesTests.cs`:
  - a staff user with an assignment but no local user gets 403
  - a disabled local user with an assignment gets 403, and after `UserDisabled` a previously allowed user gets 403 on the next request (the cache is refreshed)
  - a customer local user with an assignment gets 403

  See them fail, then change `Authorization/ProductPermissionProvider.cs`

---

## Phase 3: User Story 1 - A new tenant's admin can use Product straight away (P1) 🎯 MVP

**Independent Test**: spec.md US1.

- [ ] T008 [US1] Tests first:
  - **`FirstAdminTests.cs`**: after `TenantCreated` alone, the admin's `GET /roles` is 200; after `UserDisabled` for the admin, it is 403.
  - **`BrokerDeliveryTests.cs`**, per research.md R8: a minimal Wolverine host named `identity`, using `UseBuildingBlocksMessaging` and `PublishEvent<TenantCreated>()` on the fixture's broker and a new database, publishes `TenantCreated` with the tenant set. The Product app's admin then gets 200, polling for up to 30 seconds. A second case publishes a `UserRegistered` whose payload `TenantId` differs from the envelope's tenant: the message ends up in `product.dead-letters`, and no local user is created.

  These depend on T006 and T009; write them now and see them fail
- [ ] T009 [US1] Implement `product.roles.assign`, per data-model.md "Permissions and roles": `Authorization/ProductPermissions.cs` (+ `RolesAssign`, display name "Assign roles"). The administrator gets every permission. In `Features/ListRoles/GetRolesHandler.cs`, `canAssign` comes from `HasAsync(RolesAssign)`, per research.md R6. Update `RolesTests.cs`:
  - the administrator lists both permissions, sorted by display name
  - `canAssign` is true for the administrator and false for the viewer

  T008 and `RolesTests` must be green

---

## Phase 4: User Story 3 - An admin assigns and removes Product roles (P2)

**Independent Test**: spec.md US3.

- [ ] T010 [US3] Tests first in `RoleAssignmentTests.cs`: every row of the contracts/http.md tables for `PUT` and `DELETE`, including:
  - the order (403 before 400 before 404)
  - a customer is 404, and a user of another tenant is 404
  - the target user's next request has, or no longer has, the role's permissions

  Update `NoRolesRouteTests.cs` to the three routes in contracts/http.md. See them fail
- [ ] T011 [US3] Implement, per research.md R5:
  - `Users/UserErrors.cs` and `Users/TenantUsers.cs`
  - `Features/AssignRole/AssignRole.cs` (commands and `CommandValidator`s), `RoleAssignmentHandlers.cs` and `RoleAssignmentEndpoints.cs`

  T010 must be green

---

## Phase 5: Polish

- [ ] T012 Code generation: `./scripts/codegen.ps1 -Service product`, then commit `Product.Api/Internal/Generated/`; `-Check` must pass. Then the whole Product suite must be green
- [ ] T013 [P] e2e: in `tests/e2e/specs/product-service.spec.ts`, the anonymous call is still 401. The signed-in demo admin polls `GET /api/product/roles` with `X-Bff-App: backoffice` until it gets 200 (up to 30 seconds), and the body has `canAssign` true and the two roles
- [ ] T014 Rebuild, then run every suite: BuildingBlocks, Identity, Product and the gateway. Also run `scripts/check-analyzers.ps1` and `tools/RepoChecks images` and `packages`, then `./scripts/e2e.ps1` (all specs pass, "Topology matches.", the cleanup check clean). Check new files for comments
- [ ] T015 Dev reset (the owner's approval of 2026-11-29), per quickstart.md section 3:
  1. `./scripts/dev.ps1 reset`, then `./scripts/dev.ps1 up -Profile infra,apps`
  2. `./scripts/check-topology.ps1` must report "Topology matches."
  3. In Playwright, sign in to the backoffice as the demo admin from `deploy/dev.env`: `/api/product/roles` must return 200 with `canAssign` true. Close the browser afterwards
  4. Record in research.md how long the admin waited after Identity's seed until Product granted the role, measured from the two services' logs (SC-001, target under 5 seconds)
- [ ] T016 Record findings in research.md. Commit in chunks:
  1. docs
  2. BuildingBlocks
  3. Identity re-pin
  4. Product local users and events
  5. Product role assignment
  6. topology and e2e

  After the owner confirms, push the tag `building-blocks/v0.7.0` first, then push the branch, open the PR and watch CI

---

## Dependencies

- T001 → T002 → T003 → everything in Product. T004 can run alongside T003.
- US2: T005 → T006 → T007.
- US1: T008 (tests) can be written after T006. T009 then makes them green.
- US3: T010 → T011, after T009, because the routes need `product.roles.assign`.
- Polish: T012 after T011. T013 can run alongside T012. T014 → T015 → T016.

## Parallel Examples

- T004 (topology file) alongside T003 (re-pins).
- T013 (e2e spec) alongside T012 (codegen).

## Implementation Strategy

The MVP is Phase 1 plus US2 and US1: the demo admin can use Product as soon as the stack starts. US3 lets that admin bring in other staff. Everything ships in one PR. The dev reset comes after every check has passed, so it runs on the finished code.
