# Implementation Plan: Product Local Users and Roles

**Branch**: `026-product-local-users` | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/026-product-local-users/spec.md`

## Summary

Product learns its tenants' users from Identity's events, through its own durable queue `product`. That queue is now part of the topology file, so the demo seed reaches it whatever the start-up order.

- **Local users**: `local_users` rows are built by three idempotent, order-independent handlers.
- **First admin**: `TenantCreated` grants `product.administrator`.
- **Disabling**: `UserDisabled` removes every Product permission, because the permission provider requires a known, enabled staff user.
- **Assigning roles**: new `PUT` and `DELETE /users/{id}/roles/{role}` routes, mirroring Identity, guarded by the new `product.roles.assign`. `GET /roles` returns `canAssign` from it.
- **Per-service dead-letter queues (owner decision)**: BuildingBlocks 0.7.0 names each service's dead-letter queue `<service>.dead-letters`. Identity and Product pin it, and the topology file follows.

## Technical Context

**Language/Version**: C# 14 / .NET 10

**Primary Dependencies**:
- BuildingBlocks 0.7.0 (new)
- `Identity.Contracts` 0.2.0
- WolverineFx 6.65.1, EF Core with Npgsql

**Storage**:
- `product` database: the new `local_users` table, and a foreign key from `role_assignments` to it
- broker: Product's queue, bindings and dead-letter objects in the topology file

**Testing**:
- xUnit v3 with Testcontainers: handlers, permissions, routes, the no-roles route test, and a real broker publish from a minimal `identity` host
- BuildingBlocks messaging tests: per-service dead letters
- the e2e spec

**Target Platform**: Linux containers

**Project Type**: web service feature, a shared package change, and an infrastructure file

**Performance Goals**: a new tenant's admin can use Product within 5 seconds (SC-001); no extra calls on the request path beyond one local-user lookup inside the permission provider, which is cached

**Constraints**:
- constitution III (handlers hold logic; `MessageHandler` for events)
- constitution IV (idempotent handlers, outbox and inbox)
- constitution V (tenant from the envelope)
- constitution VI (explicit checks, `PermissionAssignmentsChanged` from handlers)
- constitution VII (tests isolated)

**Scale/Scope**:
- Product: about 12 new or changed files, a migration, about 6 test files, and the generated code
- BuildingBlocks: 1 file and 2 test files
- Identity: the re-pin
- the topology file, and the e2e spec

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable | ✅ | Product consumes `Identity.Contracts` as a pinned package; no project reference |
| II. Shared code via packages | ✅ | BuildingBlocks 0.7.0 by tag; `Identity.Contracts` 0.2.0 by tag |
| III. Handlers hold logic | ✅ | Event handlers are `MessageHandler<ProductDbContext>`; the HTTP routes map to `CommandHandler`s; `LocalUser` holds its own update rules |
| IV. Transactions and messaging | ✅ | Wolverine transactions; the handlers are idempotent and order-independent (R3); a retry on `DbUpdateException` instead of raw SQL |
| V. Multi-tenancy | ✅ | The tenant comes from the envelope and is checked against the payload; `LocalUser` is `ITenantOwned`; another tenant's user is 404 |
| VI. Authorization | ✅ | `EnsureAsync` and `HasAsync`; `PermissionAssignmentsChanged` returned from the handlers; the no-roles route test covers the new routes; `canAssign` is the screen flag |
| VII. Tests isolated | ✅ | Testcontainers and the `e2e-test` project; the dev reset is the owner's step after merge, not a test |
| VIII. Docker | ✅ | No new image |
| IX, X | ✅ | No comments, no attribution |
| Lookups | ✅ | `UserType` stores Identity's code as the message carries it, constrained to the published codes; Product owns no user-type list (data-model.md) |

**Gate: PASS.** **Post-design re-check**: PASS.

## Project Structure

### Documentation

```text
specs/026-product-local-users/
├── plan.md, research.md, data-model.md, quickstart.md
├── contracts/http.md, contracts/messaging.md
└── tasks.md
```

### Source Code

```text
src/building-blocks/BuildingBlocks.Messaging/MessagingExtensions.cs        per-service dead letters
src/building-blocks/BuildingBlocks.Messaging.Tests/                         DeadLetterQueueTests (new); UnknownMessage and PreDeclaredQueue updated

src/services/identity/Directory.Packages.props                              BuildingBlocks 0.7.0

src/services/product/
├── Directory.Packages.props                    BuildingBlocks 0.7.0, Identity.Contracts 0.2.0
├── Product.Api/
│   ├── Product.Api.csproj                      references Identity.Contracts
│   ├── Program.cs                              subscriptions, ListenToServiceQueue, retry policy
│   ├── Authorization/ProductPermissions.cs     + RolesAssign
│   ├── Authorization/ProductPermissionProvider.cs   requires a known, enabled staff user
│   ├── Persistence/LocalUser.cs (new), ProductDbContext.cs, Migrations/<ts>_LocalUsers
│   ├── Users/TenantUsers.cs, Users/UserErrors.cs (new)
│   ├── Features/LocalUsers/TenantCreatedHandler.cs, UserRegisteredHandler.cs, UserDisabledHandler.cs (new)
│   ├── Features/AssignRole/AssignRole.cs, RoleAssignmentEndpoints.cs, RoleAssignmentHandlers.cs (new)
│   ├── Features/ListRoles/GetRolesHandler.cs   canAssign
│   └── Internal/Generated/                     regenerated
└── Product.Tests/
    ├── LocalUserEventTests.cs (new)            each message, every order, redelivery, parallel delivery, tenant mismatch
    ├── FirstAdminTests.cs (new)                TenantCreated → 200 and canAssign true; disabled → 403
    ├── RoleAssignmentTests.cs (new)            the contracts/http.md tables
    ├── BrokerDeliveryTests.cs (new)            a minimal identity host publishes; Product grants
    ├── LocalUserTableTests.cs (new)            key, check constraint, foreign key
    ├── RolesTests.cs, NoRolesRouteTests.cs     updated
    └── ProductAppFixture.cs                    helpers that create local users

deploy/infra/rabbitmq/topology.json                                         Product's queue, bindings, per-service dead letters
tests/e2e/specs/product-service.spec.ts                                     200 with canAssign true
```

**Structure Decision**: the event handlers live in `Features/LocalUsers/`, and the role routes in `Features/AssignRole/`, as in Identity.

## Complexity Tracking

No deviations.
