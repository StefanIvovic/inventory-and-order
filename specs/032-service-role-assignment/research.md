# Research: One Access page for roles in every service

## R1. One contract, implemented by each service

- **Decision**: every service with roles answers the same five routes with the same shapes ([contracts/role-routes.md](contracts/role-routes.md)). `GET /roles`, `PUT` and `DELETE /users/{id}/roles/{role}` exist already and are the same in all three services. New in all three are `GET /staff` (active staff with their roles) and `GET /users/{id}/roles` (one person's roles).
- **Rationale**: the page can then treat every service alike (FR-017, FR-018), and a later service joins by answering the same routes.
- **Identity gets them too**: its `GET /users` is close, but it includes disabled users, needs another permission and carries Users page flags. Using it would make Identity a special case on the page. `GET /users` stays as it is for the Users page.
- **Alternatives**:
  - Adapters in the backoffice that hide the differences (rejected: every new service would need its own code on the page).
  - The handlers in BuildingBlocks (rejected for now: each service has its own context and user table, and principle II keeps domain types out of BuildingBlocks. Worth another look when Order adds the fourth copy).

## R2. Who may read

- **Decision**: both new routes require the service's `roles.assign`, not `roles.view`.
- **Rationale**: they return staff emails. Product's Viewer holds `roles.view`, and must not get them (FR-012).
- **Flags**: `GET /roles` already returns `canAssign`, which decides whether a tab is shown. The item flag `canAssignRoles` is false for a disabled person, who can still be opened from a list loaded before they were disabled.

## R3. The staff list in Product and Inventory

- **Decision**: `LocalUser` gets `NormalizedEmail` (trimmed, upper case, byte-order collation, null while the email is unknown), set with `Email`. The migration fills existing rows with `upper("Email")`, as Identity's tenant list did.
- **Order and paging**: by `NormalizedEmail`, then user id, keyset paged with a cursor of both. People with no email yet come last. The handler reads those with an email first, and only when they don't fill the page reads the ones without, so each read is one index range.
- **Matching**: `q` is a prefix of the email, ignoring case. A search never returns people with no email.
- **Size**: 25 by default, 1–100. No total: the range shown is enough here, and a count reads every match.
- **Alternatives**: a generated database column (rejected: the other normalized columns are set by the code, and `q` must be normalized by the same rule); leaving out people with no email (rejected: someone with access would be hidden).

## R4. Indexes

- **Decision**, in Product and Inventory:
  - `local_users (TenantId, NormalizedEmail, UserId)` including `Email`, only for active staff. Customers, who can be many, are not in it.
  - `role_assignments (TenantId, Role, UserId)`, for the role filter, as Identity has.
- **Rationale**: the same pair keeps Identity's staff list under its block limit for every filter. The plan test checks it here at 100,000 users, half of them customers, with and without filters.
- **Identity**: its `StaffListIndex` and role index already fit the new list, so it needs no migration.

## R5. The list of services

- **Decision**: `access-services.ts` provides `AccessService[]`, each with a label and a base address, through an injection token. Today: Identity, Product, Inventory. Nothing else in `access/` names a service, a role or an error code.
- **Rationale**: one new entry adds a service (FR-018). The token lets a test add a made-up fourth one (SC-008).
- **Alternatives**: asking the gateway which services exist (rejected: it has no such route and would have to know which services have roles. A new service needs backoffice screens and menu entries anyway).

## R6. The page

- **Opening**: the page asks every service `GET /roles` at once. `canAssign: true` shows the tab. `canAssign: false` or 403 hides it. Any other failure shows the tab as unavailable with **Try again**. If no tab is left, the page says the user has no access.
- **List**: one component, given a service, used by every tab. It shows email, role names from `GET /roles`, and **Roles**. The search text belongs to the page and stays when the tab changes. The role filter belongs to the list and starts at "Any".
- **Person**: a dialog with one section per available service. Each section loads `GET /users/{id}/roles` by itself, shows its own progress and error, and has a switch for each role with what it allows. Closing after a change reloads the list.
- **Messages**: a 409 or 422 shows the `detail` the service sent (FR-019). A 404 says "This service doesn't know this person yet. Someone added moments ago can take a few seconds to appear." with **Try again**. A 403 says "You can no longer assign roles here." Anything else says "The role could not be changed."
- **Switch after a failure**: it goes back to the stored value, as in today's dialog.

## R7. What goes away

- **Decision**: in the last pull request, the Users page loses its Roles button and `roles-dialog.ts`, and the Roles page and its route and menu entry go. The Users page keeps its Roles column and filter, so `roles-api.ts` stays.
- **Not removed**: `canAssignRoles` in the answer of Identity's `GET /users`. Removing a field breaks the route's contract, and it does no harm.

## Findings

- **Plans**: the staff list stays on its indexes at 100,000 users per tenant in Product and Inventory, and at 50,000 staff in Identity, for every filter, with deep pages costing about the same as the first. Identity needed no new index.
- **Role filter**: a Material select shows nothing for an option whose value is `null`, so "Any" uses an empty string, which the API leaves out.
- **Tabs**: tab content is created only when the tab is opened, so a service's list is asked for only when its tab is shown.
- **CI**: one run failed when Docker Hub's sign-in service answered 500 and 504 while pulling the Postgres image. Re-running the jobs passed with no change.
