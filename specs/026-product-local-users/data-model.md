# Data Model: Product Local Users and Roles

## `LocalUser` (table `local_users`, `ITenantOwned`)

| Field | Type | Rules |
|---|---|---|
| `TenantId` | text(64) | from the base `TenantDbContext`; stamped by the interceptor |
| `UserId` | uuid | Identity's user id |
| `UserType` | text(32), nullable | `staff` or `customer`, Identity's user-type codes as carried by its messages; check constraint `ck_local_users_user_type`; null only while just a `UserDisabled` has arrived |
| `Email` | text(256), nullable | from `UserRegistered`; null until it arrives |
| `IsDisabled` | boolean | default false; set by `UserDisabled`, never cleared |

- **Key**: (`TenantId`, `UserId`).
- **Tenant filter**: the global filter applies.
- **Domain methods**:
  - `LocalUser.Admin(userId)`, `LocalUser.Registered(userId, userType, email)` and `LocalUser.Disabled(userId)` create a row;
  - `MarkStaff()`, `Register(userType, email)` and `Disable()` update one, following research R3.
- **Codes**: the user-type codes belong to Identity; Product only stores the code a message carries, which the constitution's lookup rule allows. The check constraint keeps the column to the two codes Identity publishes for tenant users.

## `RoleAssignment` (table `role_assignments`, exists since 024)

- **New foreign key**: (`TenantId`, `UserId`) → `local_users`, with delete restricted. An assignment always belongs to a known local user.
- **Unchanged**: the key (`TenantId`, `UserId`, `Role`) and the check constraint `ck_role_assignments_role`.
- **Migration**: `LocalUsers` adds the table, the check constraint and the foreign key. Existing dev assignments: none, because nobody could be assigned before 026.

## Permissions and roles (code)

| Permission | Display name |
|---|---|
| `product.roles.view` | View roles |
| `product.roles.assign` | Assign roles |

| Role | Display name | Permissions |
|---|---|---|
| `product.administrator` | Administrator | all |
| `product.viewer` | Viewer | `product.roles.view` |

## Messages consumed

These are the `Identity.Contracts` 0.2.0 records:

| Record | Identity |
|---|---|
| `TenantCreated(TenantId, AdminUserId)` | `identity.tenant-created.v1` |
| `UserRegistered(UserId, TenantId, UserType, Email)` | `identity.user-registered.v1` |
| `UserDisabled(UserId, TenantId)` | `identity.user-disabled.v1` |

## Messages published

`PermissionAssignmentsChanged(TenantId, UserId)` is sent on Product's internal route, `product.permission-assignments`. Product publishes no integration events yet.

## Broker objects (topology file)

| Object | Name | Notes |
|---|---|---|
| exchange | `identity.events` | topic (since 025) |
| exchange, queue, binding | `identity.dead-letters` | fanout exchange; classic queue; key `identity.dead-letters` |
| exchange, queue, binding | `product.dead-letters` | the same, for Product |
| queue | `product` | classic, durable; `x-dead-letter-exchange = product.dead-letters`, `x-queue-type = classic` |
| bindings | `identity.events` → `product` | keys `identity.tenant-created.v1`, `identity.user-registered.v1`, `identity.user-disabled.v1` |
