# Implementation Plan: Shared backoffice data table

**Branch**: `035-backoffice-data-table/NN-step`, one per pull request | **Date**: 2026-12-12 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/035-backoffice-data-table/spec.md`

## Summary

One backoffice table, `app-data-table`, renders search, filters, the table, the states and the paging bar for every backoffice table. A page gives it a data source, columns as templates, its filter fields and its texts (research R3, [contract](contracts/data-table.md)). Loading uses Angular 22's `rxResource`, with the last page kept on screen while the next loads (R2). The keyset rules (cursor stack, cache, prefetch, total with page 1) move into one tested `KeysetPager` (R4).

Every table behaves the same, so three services gain what their lists lack ([contract](contracts/list-routes.md)):

- **Identity, Product and Inventory**: `/staff` reports a total (R5).
- **Product**: `/currencies` gets search, paging, a total and the default currency (R6). The product form picks currencies through `app-lookup-select` with a new `source` input.
- **Inventory**: stock history gets search, Kind and Reason filters, and a total (R7).

The eight table files (2,527 lines) shrink to under half. Delivery is 7 pull requests (R8).

## Technical Context

**Language/Version**: TypeScript with Angular 22.3 and Angular Material (backoffice); C# on .NET 10 (Identity, Product, Inventory)

**Primary Dependencies**: `rxResource` and `linkedSignal` (`@angular/core`, public API since 22.0); Material table; Wolverine HTTP endpoints; EF Core with PostgreSQL; FluentValidation through BuildingBlocks.Validation

**Storage**: no schema change. Existing indexes cover the new filters (R6, R7)

**Testing**: Vitest in the Node image for the backoffice; xUnit v3 with Testcontainers per service (`scripts/test.ps1`); Playwright in `e2e-test` (`scripts/e2e.ps1`), with the 033 screenshots unchanged

**Target Platform**: browsers through the gateway; services in Docker

**Project Type**: web application (backoffice SPA and three services)

**Performance Goals**: Previous and a prefetched Next show without waiting on the network (SC-006); totals cost what they cost on the other lists today

**Constraints**: constitution v1.10.1; no comments; options and names only from the APIs; no list returns everything at once; explicit search; Users and Stock screenshots unchanged

**Scale/Scope**: 8 tables, 1 dialog field, 1 shared component with a pager class, 3 services × 1 to 2 list routes

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable | ✅ | Each service changes only its own folder in its own PR; each table still calls only its own service (Access tabs call each service's own `/staff`) |
| II. Shared code via packages | ✅ | No BuildingBlocks or Contracts change; the table is backoffice code |
| III. Handlers hold logic | ✅ | Filtering, counting and cursors stay in the list handlers; endpoints only bind parameters |
| IV. Transactions and messaging | ✅ | Read-only queries; no messages |
| V. Multi-tenancy | ✅ | All queries keep the tenant filter; totals count only the tenant's rows |
| VI. Authorization | ✅ | Same permission checks on every route; no new route, so the no-roles test covers the changed ones as before; action flags unchanged |
| VII. Tests isolated | ✅ | Testcontainers per suite, e2e in `e2e-test`; the dev stack is only used for the manual check |
| VIII. Docker | ✅ | No image change |
| IX, X | ✅ | No comments, no attribution |
| Delivery | ✅ | Spec first; one PR per service for its query changes; the shared table alone; then the pages. Changed Wolverine endpoints ship their regenerated code as a separate commit in the same PR |

**Gate: PASS.** **Post-design re-check**: PASS. The 06 PR moves eight tables at once, and all eight are the same kind of change (UI), per the owner's choice of two UI PRs.

## Project Structure

### Documentation (this feature)

```text
specs/035-backoffice-data-table/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── list-routes.md
│   └── data-table.md
├── checklists/requirements.md
└── tasks.md
```

### Source Code (repository root)

```text
src/services/identity/Identity.Api/Features/Roles/ListStaff/          # IncludeTotal, Total (02)
src/services/identity/Identity.Api/Features/Roles/StaffRoleViews.cs
src/services/product/Product.Api/Features/Roles/ListStaff/            # IncludeTotal, Total (03)
src/services/product/Product.Api/Features/Currencies/ListCurrencies/  # Q, Size, After, IncludeTotal, DefaultCurrency (03)
src/services/product/Product.Api/Features/Currencies/CurrencyCursor.cs
src/services/inventory/Inventory.Api/Features/Roles/ListStaff/        # IncludeTotal, Total (04)
src/services/inventory/Inventory.Api/Features/Stock/ListStockEntries/ # Q, Kind, Reason, IncludeTotal (04)
src/services/*/…Api/Internal/Generated/WolverineHandlers/              # regenerated, own commit
src/services/*/…Tests/                                                 # list tests

src/web/backoffice/src/app/
├── data-table/            # new (05): data-table.ts, column.ts, keyset-pager.ts, data-source.ts, tests
├── lookups/lookup-select.ts   # source input (05)
├── users/ tenants/ products/ currencies/ warehouses/ stock/ access/   # moved onto the table (06)
└── products/product-dialog.ts # currency choice through lookup-select (06)
```

**Structure Decision**: the table lives in its own `data-table/` folder beside `layout/` and `lookups/`, like the other shared backoffice parts. API clients keep their URLs and gain the new parameters in 06.

## Pull requests

| # | Branch | Content |
|---|---|---|
| 01 | `035-backoffice-data-table/01-spec` | spec, plan, research, data model, contracts, quickstart, tasks |
| 02 | `035-backoffice-data-table/02-identity-staff-total` | failing tests, then Identity `/staff` total; codegen commit |
| 03 | `035-backoffice-data-table/03-product-lists` | failing tests, then Product `/staff` total and `/currencies` search, paging, total, default; codegen commit |
| 04 | `035-backoffice-data-table/04-inventory-lists` | failing tests, then Inventory `/staff` total and history search, kind, reason, total; codegen commit |
| 05 | `035-backoffice-data-table/05-data-table` | `app-data-table`, `KeysetPager`, `lookup-select` source, unit tests |
| 06 | `035-backoffice-data-table/06-pages` | the eight tables and the product form's currency choice on the shared parts; old copies and tests removed; e2e green with unchanged screenshots |
| 07 | `035-backoffice-data-table/07-findings` | line counts and findings in research, tasks marked done |

## Complexity Tracking

None.
