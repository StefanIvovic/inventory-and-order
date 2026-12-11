# Data model: One Access page for roles in every service

## Product and Inventory: `local_users`

| Column | Change | Notes |
|---|---|---|
| `NormalizedEmail` | new, nullable, 256, collation `C` | trimmed, upper-case `Email`; null when `Email` is null; existing rows filled with `upper("Email")` |

Rules, on `LocalUser`:
- `Register` sets `Email` and `NormalizedEmail` together. Nothing else sets either.
- `LocalUser.Normalize(string)` is the one rule, used for the column and for `q`.

Indexes:

| Index | Columns | Filter |
|---|---|---|
| `ix_local_users_staff_list` | `TenantId`, `NormalizedEmail`, `UserId`; includes `Email` | `"UserType" = 'staff' AND NOT "IsDisabled"` |
| `ix_role_assignments_role_users` (on `role_assignments`) | `TenantId`, `Role`, `UserId` | |

A user known only from `UserDisabled` has no user type, so is never listed.

## Identity

No schema change. The list reads staff with `DisabledAt` null, through the existing staff list and role indexes.

## Views, the same in every service

- `StaffRoleActions(bool CanAssignRoles)`
- `StaffMember(Guid Id, string? Email, IReadOnlyList<string> Roles, StaffRoleActions Actions)`
- `StaffList(IReadOnlyList<StaffMember> Items, string? NextCursor)`
- `UserRoles(Guid Id, string? Email, IReadOnlyList<string> Roles, StaffRoleActions Actions)`
- `StaffCursor(string? Email, Guid Id)`: the last normalized email and id of a page, Base64Url JSON like `StockCursor`. `Email` is null once the page has reached people with no email. A malformed value is 422 `invalid-cursor`. Identity's emails are never null.

`Roles` holds role names such as `inventory.operator`, in name order. Display names and permissions come from `GET /roles`.

## Backoffice

- `AccessService { label: string; url: string }`
- `AccessServices`: injection token for the ordered list
