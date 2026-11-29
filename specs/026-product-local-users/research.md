# Research: Product Local Users and Roles

Checked on 2026-11-29 against the code, and with throwaway spikes in the job scratch folder against a separate container that was removed afterwards. Versions: WolverineFx 6.65.1, `rabbitmq:4.4.1-management-alpine`.

## R1. One dead-letter queue per service

- **Finding (dev broker, read only)**: the shared `wolverine-dead-letter-queue` is used by every service that listens to anything. Identity's and Product's per-instance permission-refresh queues already carry `x-dead-letter-exchange = wolverine-dead-letter-queue`.
- **Finding (spike)**:
  - **Setting**: `UseRabbitMq(uri).AutoProvision().CustomizeDeadLetterQueueing(new DeadLetterQueue("product.dead-letters"))` exists in 6.65.1. `DeadLetterQueue(name)` sets the exchange, queue and binding key all to the name, in `Native` mode.
  - **What Wolverine declares**: with that setting, a `product` listener is declared with `x-dead-letter-exchange = product.dead-letters` and `x-queue-type = classic`. The fanout exchange `product.dead-letters`, the classic queue `product.dead-letters` (arguments `x-queue-type = classic`) and the binding between them are created.
  - **No shared queue**: no `wolverine-dead-letter-queue` appears.
- **Decision**:
  - **BuildingBlocks 0.7.0**: `UseBuildingBlocksMessaging` sets `CustomizeDeadLetterQueueing(new DeadLetterQueue($"{service}.dead-letters"))`. That covers the service queue and the per-instance permission queues.
  - **Pins**: Identity and Product both pin 0.7.0, so `identity.dead-letters` and `product.dead-letters` exist.
  - **Topology file**: it drops `wolverine-dead-letter-queue` and declares both services' dead-letter objects.
- **Consequence**: the `BuildingBlocks.Messaging.Tests` that read the shared dead-letter queue (`UnknownMessageTests`, `PreDeclaredQueueTests`) move to the subscriber's own `<name>.dead-letters`.

## R2. Consuming Identity's events

- **Decision**:
  - **Package**: Product pins `Identity.Contracts` 0.2.0. `restore-feed.ps1 -Service product` packs it from `identity-contracts/v0.2.0`, which was pushed on 2026-11-29. `nuget.config` already maps `*.Contracts` to the local feed.
  - **Subscriptions**: `Program.cs` adds `SubscribeToEvent<TenantCreated>()`, `SubscribeToEvent<UserRegistered>()`, `SubscribeToEvent<UserDisabled>()` and `ListenToServiceQueue()`. The `product` queue is bound to the three identity keys on `identity.events`.
- **Tenant**: Identity publishes all three events with the envelope tenant set. `CreateTenantHandler` and the demo seeder use `WithTenantId` or `DeliveryOptions.TenantId`, and HTTP-triggered events get it from the caller through `IdentityEnvelopeRule`; Identity's `OutboxTests` assert this. `TenantContextMiddleware` sets the tenant context from it. Each handler also checks that the payload's `TenantId` equals the context's tenant, and throws if not, so a mismatch is dead-lettered instead of being written to the wrong tenant.
- **Handlers**: `MessageHandler<ProductDbContext>` handlers, which have no permission access (constitution III).

## R3. Idempotent, order-independent local users

- **Rules**:
  - **The `LocalUser` row**: it is created by whichever of the three messages arrives first for a user. Each message only sets the fields it owns:
    - `TenantCreated` sets `UserType = staff`, because the first admin is staff by definition;
    - `UserRegistered` sets `UserType` and `Email`;
    - `UserDisabled` sets `IsDisabled = true`.

    A field never goes back: `IsDisabled` is never cleared, and the email and type from `UserRegistered` win over the placeholder's type.
  - **`TenantCreated`**: also ensures the `product.administrator` assignment exists. When it adds the assignment, it returns `PermissionAssignmentsChanged`.
  - **`UserDisabled`**: always returns `PermissionAssignmentsChanged`, so cached permissions refresh.
- **Result**: any order and any number of redeliveries end in the same state (FR-003, SC-004). The durable inbox already drops exact duplicates; the handlers tolerate redelivery anyway (constitution IV).
- **Two messages for the same user at once**: two inserts of the same key make the second transaction fail with a unique violation.
  - **Policy**: Product adds `options.Policies.OnException<DbUpdateException>().RetryWithCooldown(50ms, 250ms, 1s)`. On the retry, the row exists and the handler takes the update path.
  - **Test**: a test delivers many messages for the same user in parallel.
  - **Rejected alternatives**:
    - raw `INSERT ... ON CONFLICT`, because it bypasses the tenant-stamping interceptor (constitution V);
    - a single-threaded listener, because it doesn't help with several instances.

## R4. Permissions need a known, enabled staff user

- **Decision**: `ProductPermissionProvider` grants permissions only when all of these hold:
  - the token says `staff` with a tenant (as today);
  - a `LocalUser` exists for that tenant and user, with `UserType = staff` and `IsDisabled = false`;
  - role assignments exist.

  A staff user Product hasn't heard of yet gets nothing.
- **Rationale**: disabling must remove every permission (FR-005) even though Product keeps the assignments. An unknown user can only be a message still on its way. The first admin is known as soon as `TenantCreated` arrives, because it creates the placeholder.

## R5. Assigning and removing roles: mirror Identity

- **Routes**: `PUT` and `DELETE /users/{id:guid}/roles/{role}`, both answering 204, through `RoleAssignmentEndpoints`, which map to `AssignRoleHandler` and `UnassignRoleHandler` (`CommandHandler<ProductDbContext>`).
- **Order inside a handler**:
  1. `Permissions.EnsureAsync(product.roles.assign)`
  2. `ICommandValidation<T>.EnsureValidAsync`: the role must be a tenant role, otherwise 400 `validation-failed`
  3. find the user: `TenantUsers.FindAsync` finds only a staff user of the caller's tenant; anyone else, a customer included, is 404 `user`, as in Identity (`Identity.Api/Users/TenantUsers.cs`)
- **Assigning**: a disabled user gets 409 `user-disabled`. An existing assignment is a no-op 204. A new one returns `PermissionAssignmentsChanged`.
- **Removing**: removing your own `product.administrator` gets 409 `cannot-remove-own-admin`. A missing assignment is a no-op 204. A removal returns `PermissionAssignmentsChanged`.
- **Error codes and messages**: the same as Identity's `UserErrors`.

## R6. `canAssign`

`GetRolesHandler` returns `canAssign = await Permissions.HasAsync(product.roles.assign)`.

## R7. The topology file gains Product's queue

- **Decision**: `deploy/infra/rabbitmq/topology.json` changes as follows:
  - **removed**: `wolverine-dead-letter-queue`
  - **added exchanges**: `identity.dead-letters` and `product.dead-letters`, each fanout, with its queue and binding
  - **added queue**: `product`, with arguments `x-dead-letter-exchange = product.dead-letters` and `x-queue-type = classic`
  - **added bindings**: three from `identity.events` to `product`, keys `identity.tenant-created.v1`, `identity.user-registered.v1` and `identity.user-disabled.v1`
- **Effect on a fresh stack**: Identity's seed messages are kept in `product` even if Identity starts first.
- **The long-lived dev broker**: it still has the old objects until the planned reset. Expect `check-topology.ps1` to report `wolverine-dead-letter-queue` and the `Identity.Contracts.*` exchanges until then.

## R8. Tests through the real broker

- **Logic tests**: `Product.Tests` invokes the three handlers in process through `IMessageBus.InvokeForTenantAsync`.
- **Broker test**: one test starts a minimal Wolverine host named `identity`, using the BuildingBlocks messaging setup and `PublishEvent<TenantCreated>()`, on the fixture's broker and its own database. It publishes `TenantCreated`, and Product's app must then grant the role. This shows that the routing keys and the identities line up across packages.
- **End to end**: the demo admin, seeded at stack start, polls `GET /api/product/roles` until it gets 200 with `canAssign` true. That covers the seed path and the start-up order.

## R10. Findings from implementing

- **Route names in the no-roles report**: it lists routes with their constraints, as `PUT /users/{id:guid}/roles/{role} (Tenant)`. The test and contracts/http.md use that form.
- **`IMessageBus` is scoped**: test helpers that invoke handlers create a scope first.
- **Analyzer exclusion for migrations**: Product's `Migrations` folder lacked Identity's `.editorconfig` with `generated_code = true`. The `LocalUsers` migration's array arguments then tripped CA1861. The file is copied from Identity.
- **A brittle health test**: `HealthTests` asserted exactly one row in the migrations history. It now counts the migrations Product defines, and checks that none is recorded twice.
- **Broker test isolation**: every Product test app listens on the shared queue `product`, so on the shared broker another test's app could take the message. `BrokerDeliveryTests` therefore starts its own broker, and `ProductApp.StartAsync` accepts one.
- **Parallel delivery**: 10 parallel deliveries of the three messages for one user end in the right state. The `DbUpdateException` retry covers the insert race.
- **Codegen check**: `codegen -Check` compares with git, so new generated files fail it until they are committed.
- **Dev reset (owner-approved, done 2026-11-29)**:
  - `check-topology.ps1` reports "Topology matches."; the old `Identity.Contracts.*` exchanges and `wolverine-dead-letter-queue` are gone (SC-007);
  - in the browser, the demo admin gets 200 from `/api/product/roles` with `canAssign` true;
  - Product was ready about 2 seconds before Identity seeded.
- **Timing (SC-001)**: Identity logged "Demo tenant demo created" at 07:34:38.921, and the admin's assignment has `AssignedAt` 07:34:39.594, so the grant came 0.67 seconds after the seed.
- **Results**:
  - BuildingBlocks: 290 tests pass;
  - Identity: 237 pass;
  - Product: 67 pass;
  - gateway: 113 pass;
  - e2e: 5 specs pass, with "Topology matches." and the cleanup check clean;
  - the analyzer, image-pin and package-pin checks pass.
- **Test order, honestly**: T008's tests were implemented together with T009, so they weren't seen failing on their own first.

## R9. The reset after 026

The owner resets the dev stack once after this feature by dropping the Identity and Product databases and rerunning `./scripts/dev.ps1 up`. The broker's volume is reset too, so the old exchanges and the shared dead-letter queue go.

**Approval**: this runs only when the owner asks for it after merge, because it deletes dev data. It is not part of implementation.
