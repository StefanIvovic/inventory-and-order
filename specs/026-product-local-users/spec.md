# Feature Specification: Product Local Users and Roles

**Feature Branch**: `026-product-local-users`

**Created**: 2026-11-28

**Status**: Draft

**Input**: User description: "Product keeps its own local users and role assignments, following Identity's role model. It covers: subscribing Product to Identity's TenantCreated, UserRegistered and UserDisabled events (Identity.Contracts package) through Product's durable inbox queue; a local users table per tenant (user id, tenant, user type, email, disabled) kept up to date by those events, idempotent on redelivery and out-of-order arrival; the tenant's first admin (TenantCreated.AdminUserId) gets product.administrator automatically; a product.roles.assign permission (administrator only) with PUT and DELETE /users/{id}/roles/{role} like Identity's, refusing unknown or non-tenant roles, unknown users, users of another tenant, customers and disabled users, and refusing removal of one's own administrator role; assignment changes publish PermissionAssignmentsChanged so cached permissions refresh; disabling a user drops their Product permissions; GET /roles returns canAssign true for holders of product.roles.assign; the no-roles 403 route test covers the new routes. The owner accepts resetting the dev stack once after this feature so the demo tenant is re-seeded; no backfill from Identity is built. e2e: the demo admin now gets 200 with canAssign true. No backoffice UI change. Split from the original 025 on 2026-11-28: the messaging topology moved to 025 messaging-topology, which this feature builds on."

## User Scenarios & Testing *(mandatory)*

The users are tenant administrators and staff. Today the Product service exists but nobody holds a Product role, so every Product call is refused. This feature lets Product learn about each tenant's users from Identity, gives each new tenant's first admin full Product rights, and lets that admin grant Product roles to other staff.

### User Story 1 - A new tenant's admin can use Product straight away (Priority: P1)

When a tenant is created, by signup or by the demo seed, its first admin can call Product right away, with no manual step.

**Why this priority**: Without it no one can ever use Product, and nobody would be able to grant Product roles.

**Independent Test**: Create a tenant in Identity, then call `GET /api/product/roles` as its admin through the gateway: 200, `canAssign` true.

**Acceptance Scenarios**:

1. **Given** a tenant was just created, **When** its admin calls `GET /roles`, **Then** the answer is 200 with the catalogue and `canAssign` true.
2. **Given** a fresh stack (end-to-end or a reset dev stack), **When** Identity seeds the demo tenant at start-up, **Then** the demo admin holds Product's administrator role, every time, whichever service starts first.
3. **Given** the tenant-created message is delivered twice, or arrives before the admin's registration message, **When** both are handled, **Then** the admin holds the administrator role exactly once and is known to Product as a staff user.

---

### User Story 2 - Product keeps an up-to-date list of the tenant's users (Priority: P1)

Product keeps its own record of each tenant's users, updated from Identity's messages: a registered user is added, and a disabled user is marked disabled and loses every Product permission.

**Why this priority**: Role assignment needs to know which users exist, their type and whether they are disabled, without calling Identity on every request.

**Independent Test**: Register a staff user in Identity: Product records them. Disable them in Identity: they get 403 on every Product route, even if they held a Product role.

**Acceptance Scenarios**:

1. **Given** a staff user or a customer is registered, **When** Product handles the message, **Then** it records the user with their tenant, type and email.
2. **Given** a user holding a Product role, **When** they are disabled in Identity, **Then** within seconds every Product route answers 403 for them.
3. **Given** any of these messages is delivered more than once, **When** Product handles them, **Then** the result is the same as a single delivery.
4. **Given** a user's disabled message arrives before their registration message, **When** both are handled, **Then** the user ends up disabled.

---

### User Story 3 - An admin assigns and removes Product roles (Priority: P2)

A tenant user holding `product.roles.assign` gives a staff user of their tenant a Product role, or takes it away. The change takes effect on the user's next request.

**Why this priority**: Staff other than the first admin need Product access before the catalog features are useful, but the first admin alone already unblocks them.

**Independent Test**: As the tenant admin, assign `product.viewer` to a staff user: that user's next `GET /roles` is 200 with `canAssign` false. Remove it: the next call is 403.

**Acceptance Scenarios**:

1. **Given** an admin and a staff user of the same tenant, **When** the admin assigns a Product role, **Then** the answer is 204 and the user's next request has the role's permissions.
2. **Given** the role is already assigned, **When** it is assigned again, **Then** the answer is 204 and nothing changes.
3. **Given** a staff user with a Product role, **When** the admin removes it, **Then** the answer is 204 and the user's next request no longer has those permissions. Removing a role the user doesn't hold is also 204.
4. **Given** an unknown role, **When** it is assigned or removed, **Then** the answer is a validation error.
5. **Given** a user who is unknown to Product or belongs to another tenant, **When** a role is assigned or removed, **Then** the answer is 404.
6. **Given** a customer, **When** a role is assigned to them, **Then** the answer is 404, as for an unknown user (as in Identity). **Given** a disabled user, **When** a role is assigned to them, **Then** the answer is 409 `user-disabled`.
7. **Given** an admin, **When** they try to remove their own administrator role, **Then** the request is refused with a clear error.
8. **Given** a caller without `product.roles.assign`, **When** they assign or remove a role, **Then** the answer is 403 listing the missing permission.
9. **Given** a caller holding `product.roles.view` but not `product.roles.assign`, **When** they call `GET /roles`, **Then** `canAssign` is false; holders of `product.roles.assign` get true.

---

### Edge Cases

- **Messages that came before Product listened**: tenants and users created before this feature are never sent to Product again. No backfill is built; the owner resets the dev stack once after this feature so the demo tenant is re-seeded.
- **Start-up order on a fresh stack**: Product's queue and bindings are created by 025's topology step before any service starts, so seed messages are kept whichever service starts first.
- **Deployed environments**: services are deployed together once and then upgraded, so no backfill is needed there either (owner).
- **A message for a user of an unknown tenant**: Product records the user anyway; Product has no tenant table of its own.
- **Customers**: they are recorded but never hold Product roles and get no Product permissions.
- **The platform admin**: has no tenant and gets 403 on every Product tenant route, as before.
- **A route added later without a permission check**: the no-roles route test fails CI.
- **No UI change**: the backoffice and storefront are unchanged.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Product MUST receive Identity's tenant-created, user-registered and user-disabled messages through its own durable queue, set up the way 025 defines (exact bindings, created by the topology step), so that a message is never lost while Product is down or restarting.
- **FR-002**: Product MUST keep a local user record per tenant with the user id, tenant, user type, email and disabled flag, built only from those messages.
- **FR-003**: Handling each of those messages MUST be idempotent, and the final state MUST NOT depend on the order in which the three kinds of message arrive for the same user.
- **FR-004**: When a tenant is created, its first admin MUST be given Product's administrator role.
- **FR-005**: When a user is disabled, they MUST lose every Product permission, and any cached permissions for them MUST be refreshed.
- **FR-006**: Product MUST add the permission `product.roles.assign`, held only by the administrator role, with a display name.
- **FR-007**: `PUT /users/{id}/roles/{role}` MUST assign a Product role and `DELETE /users/{id}/roles/{role}` MUST remove it, both answering 204 and both idempotent, and both requiring `product.roles.assign`.
- **FR-008**: Assigning or removing MUST refuse an unknown role (validation error) and a user who is unknown or belongs to another tenant (404). A customer is treated as an unknown user (404), as in Identity. Assigning MUST refuse a disabled user (409). Removing MUST refuse the caller's own administrator role. The refusals use the same error shapes as Identity's role assignment.
- **FR-009**: Every change to a user's Product roles MUST publish the BuildingBlocks permission-change message, so the user's next request uses the new permissions.
- **FR-010**: `GET /roles` MUST return `canAssign` true exactly for callers holding `product.roles.assign`.
- **FR-011**: Only staff users with a tenant MUST get Product permissions; customers and the platform admin get none.
- **FR-012**: The no-roles route test MUST cover the new routes and keep passing as a merge gate.
- **FR-013**: The end-to-end test MUST show the demo admin getting 200 from `/api/product/roles` with `canAssign` true.
- **FR-014**: Product MUST consume Identity's messages through Identity's published contracts package (`Identity.Contracts` 0.2.0), not through a project reference.
- **FR-015**: Each service MUST have its own dead-letter queue, named `<service>.dead-letters`, instead of Wolverine's shared `wolverine-dead-letter-queue`. The service's queues send rejected and unknown messages there. The topology file declares it for every service that listens, and the shared helpers set it, so a new service gets it without extra code (owner decision, 2026-11-29).

### Key Entities

- **Local user**: Product's copy of a tenant user: user id, tenant, user type (staff or customer), email, disabled flag.
- **Role assignment**: a local user's Product role within a tenant (exists since 024, now filled).
- **Product permission**: now `product.roles.view` and `product.roles.assign`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A newly created tenant's admin can use Product within 5 seconds of the tenant being created, with no manual step.
- **SC-002**: After a dev-stack reset, or in every end-to-end run, the demo admin holds Product's administrator role on 100% of starts.
- **SC-003**: A role change or a disabled user takes effect on that user's next Product request.
- **SC-004**: Delivering any Identity message twice, or in any order, leaves the same users and roles as delivering each once in order.
- **SC-005**: 100% of Product routes not on the allow-list still answer 403 to a signed-in user with no Product roles.
- **SC-006**: The existing Identity, gateway, backoffice, storefront and end-to-end checks still pass.
- **SC-007**: After the dev reset, the broker holds no `wolverine-dead-letter-queue`, and each listening service's rejected messages land only in its own `<service>.dead-letters` queue.

## Assumptions

- 025 messaging-topology is merged (PR #27): Identity publishes to its topic exchange with explicit message identities, the topology step exists, and the feed restore covers `Identity.Contracts`. The tag `identity-contracts/v0.2.0` is pushed.
- The per-service dead-letter queues need a BuildingBlocks change, released as a new version within this feature.
- Identity already publishes the three messages from tenant creation, staff creation, customer registration and disabling, and its demo seed publishes tenant-created and user-registered.
- The owner resets the dev stack once after this feature (drop the Identity and Product databases and rerun `./scripts/dev.ps1 up`); no backfill from Identity is built.
- There is no re-enable in Identity yet, so a disabled user stays disabled.
- Email changes are not published by Identity; Product keeps the email it was given.
- Product roles in the backoffice UI come with the backoffice Products feature.
