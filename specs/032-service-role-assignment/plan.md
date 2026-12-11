# Implementation Plan: One Access page for roles in every service

**Branch**: `032-service-role-assignment/NN-step`, one per pull request | **Date**: 2026-12-11 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/032-service-role-assignment/spec.md`

## Summary

One Access page in the backoffice, with a tab for each service in which the user may assign roles, and a dialog with one person's roles in all of those services.

- **One contract for every service** ([contracts/role-routes.md](contracts/role-routes.md)): `GET /roles`, `GET /staff`, `GET /users/{id}/roles`, and `PUT` and `DELETE /users/{id}/roles/{role}`. The first and the last two exist in all three services. The two in the middle are new in all three (research R1).
- **Access**: the new routes need the service's `roles.assign` permission (R2).
- **Staff list in Product and Inventory**: read from their local users. These get a normalized email and two indexes (R3, R4).
- **Backoffice**: the page knows its services from one list, with one entry each. It asks every service `GET /roles` and shows those that answer `canAssign` (R5, R6).
- **Removed at the end**: the Users page's Roles button and the Roles page (R7).
- **Delivery**: 10 small pull requests, listed below.

No new events, topology entries, gateway routes, permissions, roles or BuildingBlocks changes.

## Technical Context

**Language/Version**: C# 14 / .NET 10; TypeScript with Angular 22 in the backoffice

**Primary Dependencies**: BuildingBlocks 0.8.0, WolverineFx 6.68.1, Npgsql EF Core 10.0.4; Angular Material 22 (tabs are new to the backoffice, from the same package)

**Storage**: `local_users` and `role_assignments` in Product and Inventory: one new column, two new indexes each. Identity: no change

**Testing**: xUnit v3 with Testcontainers (route tests, a plan test at 100,000 users, the no-roles route test); Vitest in the Node image; Playwright in the `e2e-test` project

**Target Platform**: Linux containers

**Project Type**: change to three existing web services and the backoffice

**Performance Goals**: a page of a staff list uses index ranges with no sequential scan, and a deep page costs at most twice the first plus 50 blocks, as for Identity's staff list (SC-004)

**Constraints**: constitution v1.10.1, I–X; one kind of change per pull request; migrations and Wolverine codegen as their own commits

**Scale/Scope**: 2 use cases in each of 3 services, 1 migration in each of 2, 1 page, 1 list component, 1 dialog, 1 API client, 1 e2e spec

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable | ✅ | Each tab and each dialog section calls only its own service, which answers from its own data or copy. No service-to-service call. The copies gain no new data: the normalized email is derived from the email they hold |
| II. Shared code via packages | ✅ | No package change. Each service has its own small handlers; sharing them is considered and rejected in R1 |
| III. Handlers hold logic, vertical slices | ✅ | `Features/Roles/ListStaff/` and `Features/Roles/GetUserRoles/` in each service |
| IV. Transactions and messaging | ✅ | New routes only read. Role changes keep returning `PermissionAssignmentsChanged` |
| V. Multi-tenancy | ✅ | The tenant filter applies; a person of another tenant is 404 |
| VI. Authorization | ✅ | `EnsureAsync(<service>.roles.assign)` first; the no-roles route test lists the new routes. `canAssign` at screen level comes from `GET /roles`, `canAssignRoles` at item level from the staff list and the person's roles |
| VII. Tests isolated | ✅ | Testcontainers; e2e in `e2e-test` |
| VIII. Docker | ✅ | No image change |
| IX, X | ✅ | No comments, no attribution |
| Lookups and seed data | ✅ | None needed: only active staff are listed, so no status list is shown |
| Delivery | ✅ | 10 pull requests below, each one kind of change |

**Gate: PASS.** **Post-design re-check**: PASS.

## Pull requests

Each row is one branch `032-service-role-assignment/NN-step` from `master` and one pull request. "Gen" marks a separate commit for generated code.

| # | Branch step | Kind | Content | Gen |
|---|---|---|---|---|
| 01 | `01-spec` | docs | spec, plan, research, data model, contract, quickstart, tasks | |
| 02 | `02-inventory-staff-indexes` | database | normalized email on local users, staff and role indexes | migration |
| 03 | `03-inventory-staff-roles` | query | Inventory `GET /staff` and `GET /users/{id}/roles` | codegen |
| 04 | `04-product-staff-indexes` | database | the same as 02 in Product | migration |
| 05 | `05-product-staff-roles` | query | the same as 03 in Product | codegen |
| 06 | `06-identity-staff-roles` | query | the same routes in Identity, over its own users | codegen |
| 07 | `07-access-page` | UI | Access page and menu entry: tabs, search, role filter, paging | |
| 08 | `08-access-roles-dialog` | UI | a person's roles in every service: give, remove, what each role allows | |
| 09 | `09-access-e2e` | test | e2e: set up a person in one place; an Inventory Manager sees only Inventory | |
| 10 | `10-one-place-for-roles` | UI | remove the Users page's Roles button and the Roles page; README line and findings as a docs commit | |

Rows go in order. The old screens keep working until row 10.

## Project Structure

### Documentation

```text
specs/032-service-role-assignment/
├── spec.md, plan.md, research.md, data-model.md, quickstart.md
├── contracts/role-routes.md
├── checklists/requirements.md
└── tasks.md
```

### Source Code

```text
src/services/{inventory,product}/<Service>.Api/
├── Persistence/LocalUser.cs            NormalizedEmail
├── Persistence/<Service>DbContext.cs   column, two indexes
├── Persistence/Migrations/             StaffListIndexes
└── Features/Roles/
    ├── StaffRoleViews.cs               StaffMember, StaffList, UserRoles, StaffRoleActions
    ├── StaffCursor.cs
    ├── ListStaff/                      ListStaff (with validator), ListStaffHandler, ListStaffEndpoint
    └── GetUserRoles/                   GetUserRoles, GetUserRolesHandler, GetUserRolesEndpoint
src/services/identity/Identity.Api/Features/Roles/      the same two use cases
src/services/*/<Service>.Tests/                         StaffListTests, UserRolesTests, StaffListPlanTests
src/web/backoffice/src/app/access/
├── access-services.ts                  the list of services
├── access-api.ts                       the contract's client, given a service
├── access-page.ts                      tabs
├── staff-roles-list.ts                 one service's list
└── person-roles-dialog.ts              one section per service
tests/e2e/specs/access.spec.ts
```

**Structure Decision**: both use cases belong to each service's `Roles` area, next to assigning and removing. In the backoffice `access/` is a folder of its own, because it belongs to no single service.

## Complexity Tracking

No deviations.
