# Implementation Plan: Inventory product search

**Branch**: `031-inventory-product-search/NN-step`, one per pull request | **Date**: 2026-12-09 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/031-inventory-product-search/spec.md`

## Summary

Inventory answers the Receive stock screen's product search itself, from the product copy it already keeps from Product's events (feature 030). Then receiving stock needs Inventory roles only.

- **Route**: `GET /products` in Inventory (`/api/inventory/products` through the gateway). It reads `product_copies`, active rows only, prefix of SKU or name, ordered by SKU, keyset paged (research R1, R2).
- **Access**: `inventory.stock.view`, so Viewer, Operator and Manager (R3).
- **Backoffice**: the receive dialog calls the new route instead of Product's staff list, offers "More products", and its no-match message mentions the short delay for new products (R4).
- **Delivery**: 4 small pull requests, listed below.

No new tables, migrations, events, topology entries, gateway routes or BuildingBlocks changes.

## Technical Context

**Language/Version**: C# 14 / .NET 10; TypeScript with Angular 22 in the backoffice

**Primary Dependencies**: as in 030: BuildingBlocks 0.7.0, WolverineFx 6.65.1, Npgsql EF Core 10.0.4

**Storage**: the existing `product_copies` table and its indexes `(TenantId, NormalizedSku)` unique and `(TenantId, NormalizedName)`; no schema change

**Testing**: xUnit v3 with Testcontainers (route tests, a plan test at 100,000 products, the existing no-roles route test picks up the new route); Vitest in the Node image; Playwright in the `e2e-test` project

**Target Platform**: Linux containers

**Project Type**: change to an existing web service and the backoffice

**Performance Goals**: a page answers from index ranges with no sequential scan, and a deep page costs at most twice the first, as for the Stock list (SC-003)

**Constraints**: constitution v1.9.0, I–X; one kind of change per pull request; Wolverine codegen as its own commit

**Scale/Scope**: Inventory 1 use case folder (4 files), 1 view file, 1 cursor, 2 test files; backoffice 1 API client, 1 dialog change; 1 e2e spec

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable | ✅ | The screen stops calling Product; Inventory answers from its own data. No service-to-service call |
| II. Shared code via packages | ✅ | No package change |
| III. Handlers hold logic, vertical slices | ✅ | `Features/ProductCopies/SearchProducts/` with query and validator, handler, endpoint; views and cursor in `Features/ProductCopies/` |
| IV. Transactions and messaging | ✅ | Read-only query; the copy stays in step through the existing durable inbox, retries and version rule |
| V. Multi-tenancy | ✅ | The tenant filter on `product_copies` applies; another tenant's products never appear |
| VI. Authorization | ✅ | `EnsureAsync(inventory.stock.view)` first; the no-roles route test covers the route. The search offers no action on its items, so it carries no action flags, like the lookups route; receiving keeps its `canReceive` flag on the stock list |
| VII. Tests isolated | ✅ | Testcontainers; e2e in `e2e-test` |
| VIII. Docker | ✅ | No image change |
| IX, X | ✅ | No comments, no attribution |
| Lookups and seed data | ✅ | None needed |
| Delivery | ✅ | 4 pull requests below, each one kind of change |

**Gate: PASS.** **Post-design re-check**: PASS.

## Pull requests

Each row is one branch `031-inventory-product-search/NN-step` from `master` and one pull request. "Gen" marks a separate commit for generated code.

| # | Branch step | Kind | Content | Gen |
|---|---|---|---|---|
| 01 | `01-spec` | docs | spec, plan, research, data model, contract, quickstart, tasks | |
| 02 | `02-product-search` | query | `GET /products`: query, validator, handler, endpoint, cursor; route tests and plan test | codegen |
| 03 | `03-receive-dialog-search` | UI | receive dialog uses Inventory's search, More products, new no-match message | |
| 04 | `04-operator-receives-e2e` | test | e2e: a staff user with only Inventory's Operator role receives stock | |

Rows go in order.

## Project Structure

### Documentation

```text
specs/031-inventory-product-search/
├── spec.md, plan.md, research.md, data-model.md, quickstart.md
├── contracts/http.md
├── checklists/requirements.md
└── tasks.md
```

### Source Code

```text
src/services/inventory/Inventory.Api/Features/ProductCopies/
├── ProductCopyViews.cs                 ProductMatch, ProductMatchList
├── ProductCopyCursor.cs
└── SearchProducts/                     SearchProducts (with validator), SearchProductsHandler, SearchProductsEndpoint
src/services/inventory/Inventory.Api/Internal/Generated/   codegen
src/services/inventory/Inventory.Tests/ProductSearchTests.cs, ProductSearchPlanTests.cs
src/web/backoffice/src/app/stock/product-search-api.ts, receive-dialog.ts
tests/e2e/specs/inventory-operator.spec.ts
```

**Structure Decision**: the search belongs to the `ProductCopies` area, because it reads that area's data. The query and its validator share one file, as the existing queries do.

## Complexity Tracking

No deviations.
