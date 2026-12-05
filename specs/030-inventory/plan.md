# Implementation Plan: Inventory

**Branch**: `030-inventory/NN-step`, one per pull request | **Date**: 2026-12-02 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/030-inventory/spec.md`

## Summary

A third service, Inventory, built like Product (024–027), that keeps warehouses and a stock ledger per tenant, plus the Product and backoffice changes that use it.

- **Service**: own folder, database, compose, CI and gateway route `/api/inventory/**`; roles Viewer, Operator, Manager; local users from Identity's events.
- **Warehouses**: code (fixed), name, address, active or inactive; deactivation only when empty.
- **Ledger**: immutable entries; on-hand per product and warehouse and per product, kept under a per-product row lock (research R2); receipts and adjustments retry-safe through an `Idempotency-Key` (R3).
- **Product copy**: from Product's events, made order-independent by an additive `Version` in `Product.Contracts` 0.2.0 (R4, R5).
- **Events**: `Inventory.Contracts` 0.1.0 with `StockChanged` on `inventory.events` (R9). Product keeps `OnHand` per product and the customer catalog shows only products in stock (R10).
- **Backoffice**: Warehouses and Stock pages, and optional first stock in the product dialog (R11).
- **Delivery**: 38 small pull requests (constitution v1.8.0), listed below.

No BuildingBlocks changes.

## Technical Context

**Language/Version**: C# 14 / .NET 10; TypeScript with Angular 22 in the backoffice

**Primary Dependencies**: BuildingBlocks 0.7.0 (AspNetCore, EntityFrameworkCore, Lookups, Messaging, Validation, Testing), Identity.Contracts 0.2.0, Product.Contracts 0.2.0, WolverineFx 6.65.1, Npgsql EF Core 10.0.4

**Storage**: new PostgreSQL `inventory` database (port `INVENTORY_DB_PORT=5403`, already reserved); additive columns in Product's `products` table; broker: `inventory.events`, `inventory` queue, `inventory.dead-letters`, new bindings

**Testing**: xUnit v3 with Testcontainers for Inventory and Product (handlers, routes, concurrency, idempotency, event order, plan test, contracts, no-roles test); Vitest in the Node image for the backoffice; Playwright in the `e2e-test` project

**Target Platform**: Linux containers

**Project Type**: web service (new), plus changes in Product, the gateway, the backoffice and the deploy files

**Performance Goals**: a page of 25 uses an index range with no sequential scan, and a deep page costs at most twice the first (as 027); a stock change reaches the storefront within 5 seconds (SC-002)

**Constraints**: constitution I–X; v1.8.0 delivery rules (one kind of change per pull request, generated code as its own commit)

**Scale/Scope**: Inventory about 45 files in 8 slices, 6 migrations (Initial, Users, Lookups, Warehouses, ProductCopies, Ledger), about 15 test files; Product 2 migrations, 2 handlers, 1 query change; backoffice 2 pages, 4 dialogs, 1 dialog change; topology, gateway, compose, CI and e2e files

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable | ✅ | Own folder, database, compose, CI; Product and Inventory talk only through events; the add-product dialog calls both from the browser, with no service chain |
| II. Shared code via packages | ✅ | `Inventory.Contracts` 0.1.0 is new; `Product.Contracts` 0.2.0 is additive (`Version`); both tagged after their pull requests merge, with the owner's approval |
| III. Handlers hold logic | ✅ | `Warehouse.Deactivate` and `StockLevel.Receive`/`Adjust` hold the rules; handlers orchestrate |
| IV. Transactions and messaging | ✅ | Outbox for `StockChanged` and Product's events; idempotency keys stored with the entry in the same transaction; version checks make consumers idempotent |
| V. Multi-tenancy | ✅ | Every table is `ITenantOwned`; another tenant's warehouse or product is 404 |
| VI. Authorization | ✅ | Roles and permissions in code; `EnsureAsync` first; `canCreate`, `canEdit`, `canDeactivate`, `canReceive`, `canAdjust` flags; the no-roles route test with the lookups route checked for 401 |
| VII. Tests isolated | ✅ | Testcontainers; `e2e-test` with `inventory-db` on tmpfs |
| VIII. Docker | ✅ | Postgres from `POSTGRES_IMAGE`; no new image |
| IX, X | ✅ | No comments, no attribution |
| Lookups and seed data | ✅ | Three lookups at fixed ids, seeded on start |
| Delivery (v1.8.0) | ✅ | 38 pull requests below, each one kind of change; migrations and Wolverine codegen as their own commits |

**Gate: PASS.** **Post-design re-check**: PASS.

## Pull requests

Each row is one branch `030-inventory/NN-step` from `master` and one pull request. Every pull request leaves the system working and its tests green. "Gen" marks a separate commit for generated code (migration or Wolverine codegen).

| # | Branch step | Kind | Content | Gen |
|---|---|---|---|---|
| 01 | `01-spec` | docs | spec, plan, research, data model, contracts, quickstart, tasks | |
| **Service skeleton** | | | | |
| 02 | `02-service-project` | service | `Inventory.slnx`, Api with `Program`, health, empty `InventoryDbContext` and Wolverine store, test fixture, health and authentication tests | migration, codegen |
| 03 | `03-container` | deploy | `Dockerfile`, `compose.yaml`, `deploy/compose.yaml` include, `dev.env` user and password, e2e compose with tmpfs | |
| 04 | `04-ci` | ci | `inventory.yml` (build, test, codegen guard, smoke start), `deploy.yml` and `e2e.yml` paths | |
| 05 | `05-gateway-route` | gateway | route `api-inventory`, cluster, route-table and forwarding tests | |
| 06 | `06-contracts-project` | package | empty packable `Inventory.Contracts` (prefix `inventory-contracts/v`), contracts package test | |
| **Users and roles** | | | | |
| 07 | `07-user-tables` | database | `local_users`, `role_assignments`, table tests | migration |
| 08 | `08-roles-route` | route | permissions and roles in code, permission provider, `GET /roles`, no-roles route test | codegen |
| 09 | `09-identity-events` | messaging | `TenantCreated` (first admin → Manager), `UserRegistered`, `UserDisabled` handlers; `inventory` queue, dead letters and Identity bindings in the topology file | codegen |
| 10 | `10-role-assignment` | command | `PUT`/`DELETE /users/{id}/roles/{role}` | codegen |
| **Lookups** | | | | |
| 11 | `11-lookup-tables` | database | lookup tables and seeding of the three types | migration |
| 12 | `12-lookups-route` | route | `GET /lookups/{typeCode}/values` | codegen |
| **Warehouses** | | | | |
| 13 | `13-warehouse-table` | database | `warehouses`, `Warehouse` entity, table tests | migration |
| 14 | `14-create-warehouse` | command | `POST /warehouses`, duplicate-code mapper | codegen |
| 15 | `15-change-warehouse` | command | `PUT /warehouses/{id}` | codegen |
| 16 | `16-list-warehouses` | query | `GET /warehouses`, `GET /warehouses/{id}`, plan test | codegen |
| **Product versions and copy** | | | | |
| 17 | `17-product-version-column` | database (Product) | `products.Version`, incremented with each change | migration |
| 18 | `18-product-event-version` | package (Product) | `Product.Contracts` 0.2.0 with `Version`; Product sets it; tag after merge | codegen |
| 19 | `19-product-copy-table` | database | `product_copies` | migration |
| 20 | `20-product-events` | messaging | Inventory consumes the four Product events with the version rule; bindings in the topology file; **dev reset afterwards, with the owner's approval** | codegen |
| **Ledger** | | | | |
| 21 | `21-ledger-tables` | database | `product_stock`, `stock_levels`, `stock_entries`, constraints and table tests | migration |
| 22 | `22-receive-stock` | command | `POST /stock/receipts`, row lock (R2), idempotency (R3), concurrency test | codegen |
| 23 | `23-adjust-stock` | command | `POST /stock/adjustments`, below-zero rule | codegen |
| 24 | `24-deactivate-warehouse` | command | `POST /warehouses/{id}/deactivate`, empty-warehouse rule | codegen |
| 25 | `25-stock-list` | query | `GET /stock`, plan test | codegen |
| 26 | `26-stock-history` | query | `GET /stock/{productId}/{warehouseId}/entries` | codegen |
| **Stock events and availability** | | | | |
| 27 | `27-stock-changed-event` | messaging | `StockChanged` in `Inventory.Contracts` 0.1.0, published by receive and adjust; `inventory.events` in the topology file; tag after merge | codegen |
| 28 | `28-product-stock-columns` | database (Product) | `OnHand`, `StockVersion`, catalog partial index | migration |
| 29 | `29-product-stock-events` | messaging (Product) | Product consumes `StockChanged` with the version rule; binding on the `product` queue | codegen |
| 30 | `30-catalog-in-stock` | query (Product) | customer catalog shows only `OnHand > 0`; storefront e2e receives stock first | codegen |
| **Backoffice** | | | | |
| 31 | `31-warehouses-page` | UI | Warehouses list page, menu entry, API client | |
| 32 | `32-warehouse-dialogs` | UI | create, edit and deactivate dialogs | |
| 33 | `33-stock-page` | UI | Stock list page with warehouse filter, menu entry, API client | |
| 34 | `34-stock-history` | UI | history panel | |
| 35 | `35-receive-dialog` | UI | receive dialog with `Idempotency-Key` | |
| 36 | `36-adjust-dialog` | UI | adjust dialog with reason | |
| 37 | `37-product-first-stock` | UI | optional first stock in the product dialog, retry (R11) | |
| 38 | `38-inventory-e2e` | test | e2e spec for the quickstart flow | |

Order: each group depends on the one before; within a group, rows go in order. 31–32 can start after 16; 33–36 after 26.

## Project Structure

### Documentation

```text
specs/030-inventory/
├── plan.md, research.md, data-model.md, quickstart.md
├── contracts/http.md, contracts/events.md
├── checklists/requirements.md
└── tasks.md
```

### Source Code

```text
src/services/inventory/
├── Inventory.slnx, Directory.Build.props, Directory.Packages.props, nuget.config, codegen.env
├── Dockerfile, compose.yaml
├── Inventory.Contracts/                StockChanged
├── Inventory.Api/
│   ├── Program.cs
│   ├── Authorization/                  InventoryPermissions, InventoryRoles, InventoryPermissionProvider
│   ├── Stock/                          lookups, errors, StockEvents
│   ├── Persistence/                    InventoryDbContext, LocalUser, RoleAssignment, Warehouse, ProductCopy,
│   │                                   ProductStock, StockLevel, StockEntry, StartupTasks, UniqueViolationMapper, Migrations/
│   ├── Features/Roles, LocalUsers, Lookups, Warehouses, ProductCopies, Stock (one folder per use case in each)
│   ├── Health/
│   └── Internal/Generated/
└── Inventory.Tests/

src/services/product/                   Version, OnHand, StockVersion; StockChangedHandler; catalog filter; Product.Contracts 0.2.0
src/gateway/                            api-inventory route
src/web/backoffice/src/app/warehouses/, stock/, products/ (dialog change), shell/
deploy/compose.yaml, deploy/dev.env, deploy/infra/rabbitmq/topology.json
tests/e2e/compose.e2e.yaml, tests/e2e/specs/inventory.spec.ts, storefront-catalog.spec.ts
.github/workflows/inventory.yml, deploy.yml, e2e.yml
```

**Structure Decision**: Inventory mirrors Product's layout (research R1). The domain folder is `Stock/`, as Product's is `Catalog/`.

## Complexity Tracking

No deviations.
