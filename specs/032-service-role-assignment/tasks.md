# Tasks: One Access page for roles in every service

**Input**: Design documents from `specs/032-service-role-assignment/`

**Prerequisites**: plan.md (pull request table), spec.md, research.md, data-model.md, contracts/role-routes.md, quickstart.md

**Tests**: Included. Write each test first and see it fail. Backoffice unit tests run in the Node image (README "Tests"), never on the host; e2e only through `./scripts/e2e.ps1`.

**Global rules**:
- Each phase below is **one pull request** on its own branch `032-service-role-assignment/NN-step` from `master`. Start a phase only after the previous one is merged.
- A pull request holds one kind of change. Migrations and Wolverine codegen (`scripts/codegen.ps1 -Service <service>`) go in their own commits.
- Before opening each pull request: rebuild, run the affected tests, and for a service `scripts/codegen.ps1 -Service <service> -Check`; for UI and test pull requests also `./scripts/e2e.ps1`.
- No comments; no attribution; search runs on Enter or the button only; each part of a screen calls only its own service.
- Service paths are relative to `src/services/<service>/`; backoffice paths to `src/web/backoffice/src/app/`.

---

## Phase 1 — PR 01 `01-spec` (docs)

- [x] T001 Commit spec.md, plan.md, research.md, data-model.md, contracts/, quickstart.md, checklists/ and tasks.md in `specs/032-service-role-assignment/`, docs only, and open the pull request

---

## Phase 2 — PR 02 `02-inventory-staff-indexes` (database)

**Goal**: Inventory's local users can be listed by email (research.md R3, R4).

**Independent test**: after the migration, an existing local user has its normalized email, and both indexes exist.

- [x] T002 Tests first: `Inventory.Tests/LocalUserTableTests.cs`: `Register` stores the normalized email and a second `Register` updates it; a user known only from `TenantCreated` or `UserDisabled` has none; both indexes exist with their filter and columns. New `Inventory.Tests/StaffListMigrationTests.cs`: rows written before the migration get theirs, and a null email stays null (as Identity's `TenantListMigrationTests`). See them fail
- [x] T003 `Inventory.Api/Persistence/LocalUser.cs`: `LocalUser.NormalizedEmail` per data-model.md and `LocalUser.Normalize`
- [x] T004 `Inventory.Api/Persistence/InventoryDbContext.cs`: the column and the two indexes of data-model.md
- [x] T005 Migration `StaffListIndexes` with the backfill, in `Inventory.Api/Persistence/Migrations/`, as its own commit. T002 green

---

## Phase 3 — PR 03 `03-inventory-staff-roles` (query) [US1, US2, US3]

**Goal**: Inventory's `GET /staff` and `GET /users/{id}/roles` per contracts/role-routes.md.

**Independent test**: a Manager lists staff with their roles; an Operator gets 403 from both routes.

- [x] T006 [P] [US3] Tests first: `Inventory.Tests/StaffListTests.cs`:
  - active staff with their role names, ordered by email; customers, disabled users, users with no type and another tenant's users never appear;
  - `q` is a prefix of the email, ignoring case, with special characters matched literally; `role` filters; both together;
  - `size` default 25, paging with no repeats or gaps, null `nextCursor` on the last page;
  - people with no email come last, across a page boundary too, and never match a `q`;
  - 400 `validation-failed` for size 0 or 101, `q` over 256 characters and an unknown role; 422 `invalid-cursor`;
  - 403 for Viewer, Operator and no role.

  See them fail
- [x] T007 [P] [US1] Tests first: `Inventory.Tests/UserRolesTests.cs`: a person's roles and email, and `canAssignRoles` true; a disabled person has `canAssignRoles` false; 404 for an unknown user, a customer and another tenant's user; 403 for Viewer, Operator and no role; after `PUT` and `DELETE` the answer follows. See them fail
- [x] T008 [P] [US3] Tests first: `Inventory.Tests/StaffListPlanTests.cs` at 100,000 users in the tenant, half of them customers, 1 staff user in 10 disabled, 1 in 10 a Viewer, and a second tenant of the same size: for no filter, `q`, `role`, and `q` with `role`, no sequential scan, and a deep page costs at most twice the first plus 50 blocks (as Identity's `StaffListPlanTests`). See them fail
- [x] T009 [US1] `Inventory.Api/Features/Roles/StaffRoleViews.cs` and `StaffCursor.cs` per data-model.md "Views" (`StaffCursor.Email`, `StaffCursor.Id`)
- [x] T010 [US3] `Inventory.Api/Features/Roles/ListStaff/`: `ListStaff.cs` with its validator (limits per contracts/role-routes.md), `ListStaffHandler.cs` (`EnsureAsync(InventoryPermissions.RolesAssign)` first; people with an email, then those without, per research.md R3; `LocalUser.NormalizedEmail` per data-model.md), `ListStaffEndpoint.cs` (`[WolverineGet("/staff")]`). T006 and T008 green
- [x] T011 [US1] `Inventory.Api/Features/Roles/GetUserRoles/`: query, handler (`EnsureAsync(InventoryPermissions.RolesAssign)` first, then `TenantUsers.FindStaffAsync`), endpoint (`[WolverineGet("/users/{id:guid}/roles")]`). T007 green; add both routes to `NoRolesRouteTests.cs`
- [x] T012 [US1] `codegen` commit

---

## Phase 4 — PR 04 `04-product-staff-indexes` (database)

**Goal**: the same as phase 2 in Product.

- [x] T013 Tests first in `Product.Tests/LocalUserTableTests.cs` and `Product.Tests/StaffListMigrationTests.cs`, as T002. See them fail
- [x] T014 `Product.Api/Persistence/LocalUser.cs` and `ProductDbContext.cs`, as T003 and T004 (`LocalUser.NormalizedEmail` per data-model.md)
- [x] T015 Migration `StaffListIndexes` with the backfill, as its own commit. T013 green

---

## Phase 5 — PR 05 `05-product-staff-roles` (query) [US1, US2, US3]

**Goal**: the same as phase 3 in Product. Administrator may read; Viewer may not.

**Independent test**: a Product Viewer reads `GET /roles` and gets 403 from `GET /staff`.

- [x] T016 [P] [US3] Tests first: `Product.Tests/StaffListTests.cs` and `Product.Tests/StaffListPlanTests.cs`, as T006 and T008. See them fail
- [x] T017 [P] [US1] Tests first: `Product.Tests/UserRolesTests.cs`, as T007. See them fail
- [x] T018 [US1] `Product.Api/Features/Roles/`: views, cursor, `ListStaff/` and `GetUserRoles/`, as T009–T011 with `ProductPermissions.RolesAssign`. T016 and T017 green; both routes in `NoRolesRouteTests.cs`
- [x] T019 [US1] `codegen` commit

---

## Phase 6 — PR 06 `06-identity-staff-roles` (query) [US1, US3]

**Goal**: the same two routes in Identity, over its own users, with no schema change (research.md R1, R4).

**Independent test**: Identity's Administrator gets the same shapes from `/api/identity/staff` as from Inventory's.

- [x] T020 [P] [US3] Tests first: `Identity.Tests/Users/StaffRoleListTests.cs`, as T006 without the missing emails, and the new route in `Identity.Tests/Users/StaffListPlanTests.cs`. See them fail
- [x] T021 [P] [US1] Tests first: `Identity.Tests/Users/UserRolesTests.cs`, as T007, with Identity's Viewer refused. See them fail
- [x] T022 [US1] `Identity.Api/Features/Roles/`: views, cursor, `ListStaff/` and `GetUserRoles/` with `IdentityPermissions.RolesAssign`. `GET /users` does not change. T020 and T021 green; both routes in `NoRolesRouteTests.cs`
- [x] T023 [US1] `codegen` commit

---

## Phase 7 — PR 07 `07-access-page` (UI) [US2, US3, US5]

**Goal**: the Access page lists staff and their roles for each service the user may assign in (research.md R5, R6). It is read-only until phase 8.

**Independent test**: with `canAssign` from Inventory only, the page shows only Inventory and calls no other service after the first `GET /roles`.

- [x] T024 [P] [US2] Tests first: `access/access-api.spec.ts`: each call of contracts/role-routes.md goes to the given service's address, with empty parameters left out. See them fail
- [x] T025 [US2] Tests first: `access/access-page.spec.ts`:
  - `canAssign` shows a tab; `canAssign` false or 403 hides it; another failure shows it as unavailable with Try again; no tab left says the user has no access;
  - the search text stays when the tab changes;
  - a platform admin sees "This page isn't available to you.";
  - [US5] a made-up fourth service, added through the token with its own roles, gets a working tab.

  See them fail
- [x] T026 [US3] Tests first: `access/staff-roles-list.spec.ts`: email and role names, "No roles", "No email yet"; Enter or the button searches and typing doesn't; the role filter offers the service's roles and starts at Any; Previous and Next; no match says nobody matches and that someone added moments ago can take a few seconds to appear; a stale answer is ignored; `invalid-cursor` starts again. See them fail
- [x] T027 [US2] `access/access-services.ts` and `access/access-api.ts` (data-model.md "Backoffice"). T024 green
- [x] T028 [US3] `access/staff-roles-list.ts`. T026 green
- [x] T029 [US2] `access/access-page.ts`, the route in `app.routes.ts`, and the **Access** entry after Users in `shell/shell.ts` for tenant staff. T025 green; the menu in `shell` unit tests and in the `backoffice-staff` and `backoffice-tenants` e2e specs updated

---

## Phase 8 — PR 08 `08-access-roles-dialog` (UI) [US1, US2, US5]

**Goal**: give and remove a person's roles in every available service, in one dialog (research.md R6).

**Independent test**: give Product's Viewer and Inventory's Operator in one dialog; each request goes to its own service.

- [x] T030 [US1] Tests first: `access/person-roles-dialog.spec.ts`:
  - a section for each available service, with every role, what it allows, and the held ones on;
  - a switch sends `PUT` or `DELETE` to its own service only, and is off limits while saving;
  - a 409 shows the service's `detail` and the switch goes back; 403, 404 and other failures show the messages of research.md R6, and 404 and a failed load offer Try again;
  - one service failing leaves the others working;
  - for a disabled person, only roles they hold can be changed;
  - [US5] a made-up fourth service shows its own role names and refusal text.

  See them fail
- [x] T031 [US1] `access/person-roles-dialog.ts`. T030 green
- [x] T032 [US1] Tests first, then code: **Roles** in `access/staff-roles-list.ts` shows only with `canAssignRoles`, opens the dialog, and the list reloads after a change

---

## Phase 9 — PR 09 `09-access-e2e` (test) [US1, US2]

**Goal**: prove SC-001, SC-005 and SC-007 end to end.

- [x] T033 [US1] `tests/e2e/specs/access.spec.ts`: the demo admin adds a staff user on Users, opens them on Access and gives Product's Viewer and Inventory's Operator in one dialog; that person opens Products, receives stock, and has no access to Access
- [x] T034 [US2] In the same file: a user with only Inventory's Manager role sees only the Inventory tab and gives a colleague Operator; after the first `GET /roles`, nothing on the page calls `/api/identity/` or `/api/product/`; both services' `GET /staff` answer them 403

  Run `./scripts/e2e.ps1` and the cleanup check

---

## Phase 10 — PR 10 `10-one-place-for-roles` (UI) [US4]

**Goal**: roles are managed on Access only (research.md R7).

**Independent test**: the menu has no Roles, and the Users page has no Roles button.

- [x] T035 Docs commit first: README's backoffice line (roles and what they allow are under Access), findings in research.md
- [x] T036 [US4] Tests first: `users/users-page.spec.ts` (no Roles button; everything else as before) and the `shell` and route tests (no Roles entry). See them fail
- [x] T037 [US4] Remove the Roles button and `users/roles-dialog.ts` with its spec, `UsersApi.assign` and `UsersApi.remove`, `roles/roles-page.ts` with its spec, its route and its menu entry. Keep `roles/roles-api.ts` for the Users page. T036 green
- [x] T038 [US4] `tests/e2e/specs/backoffice-staff.spec.ts` gives the Viewer role on Access, and it and `backoffice-tenants.spec.ts` expect the new menu. Run `./scripts/e2e.ps1` and the cleanup check
- [x] T039 Mark this feature's tasks complete, in a docs commit

---

## Dependencies

- Phases run in order 1 → 10, each after the previous pull request merges.
- Phase 3 needs 2, and 5 needs 4. Phases 7 and 8 need 3, 5 and 6. Phase 10 comes last, so roles can be assigned in the backoffice at every point.

## Parallel opportunities

- Test files marked [P] within a phase.

## Implementation strategy

- **MVP**: phases 1–8. After phase 8, an admin can set up a person in every service (US1, US2, US3).
- **Then**: phase 9 locks it in end to end, and phase 10 removes the old screens (US4).
