# Implementation Plan: Order

**Branch**: `038-order/NN-step`, one per pull request | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/038-order/spec.md`

## Summary

A fourth service, Order, built like Inventory (030), plus the Inventory, Product and frontend changes that use it.

- **Service**: its own folder, database, compose, CI and gateway route `/api/order/**`.
  - Staff roles Viewer and Manager; fixed customer permissions.
  - Local users (staff and customers) from Identity's events.
  - An Order tab on Access.
- **Reservations in Inventory**: `Reserved` per product, and reservations per order, all or nothing under the existing per-product lock (research R2, R3). Adjustments can't go below what is reserved.
- **Messages**: `Inventory.Contracts` 0.2.0 holds two commands (reserve, release), two replies and `ProductAvailabilityChanged` (R4–R6).
  - Product switches its in-stock rule to available quantity (R5).
  - Order keeps a product and availability copy (R7).
- **Cart and orders**: a server cart with one currency, place order with an `Idempotency-Key` and a shop-unique number, reservation replies, and cancel by a Manager (R8–R10). Staff and customer lists use the shared table's paging (R12).
- **Frontends**:
  - storefront: add to cart, cart, My orders, order page;
  - backoffice: Orders, order page with cancel, Reserved and Available on Stock (R13).
- **Delivery**: 40 small pull requests (constitution v1.8.0), listed below.

No BuildingBlocks changes.

## Technical Context

**Language/Version**: C# 14 / .NET 10; TypeScript with Angular 22.3 in both SPAs

**Primary Dependencies**:
- BuildingBlocks 0.8.0: AspNetCore, EntityFrameworkCore, Lookups, Messaging, Validation, Testing.
- Identity.Contracts 0.2.0, Product.Contracts 0.2.0, Inventory.Contracts 0.2.0 (new release).
- WolverineFx 6.68.1, Npgsql EF Core 10.0.4.

**Storage**:
- A new PostgreSQL `order` database on port `ORDER_DB_PORT=5404`, already reserved.
- Inventory: one column and two tables. Product: one column renamed.
- Broker: the `order` queue, `order.dead-letters`, the command route into `inventory`, and new bindings.

**Testing**:
- **.NET**: xUnit v3 with Testcontainers for Order, Inventory and Product. Covered: handlers, routes, ownership, concurrency of reservations and placement, idempotency, event order, plan tests, contracts and the no-roles test.
- **SPAs**: Vitest in the Node image for both.
- **End to end**: Playwright in the `e2e-test` project.

**Target Platform**: Linux containers

**Project Type**: a new web service, plus changes in Inventory, Product, the gateway, both SPAs and the deploy files

**Performance Goals**:
- A list page of 25 uses an index range with no sequential scan.
- A placed order is Confirmed or Rejected within 5 seconds (SC-002).
- Released units return within 5 seconds (SC-005).

**Constraints**: constitution I–X (v1.10.1); v1.8.0 delivery rules (one kind of change per pull request, generated code in its own commit)

**Scale/Scope**:
- **Order**: about 55 files in 7 slices, 6 migrations (Initial, Users, Lookups, ProductCopies, Carts, Orders), about 18 test files.
- **Inventory**: 1 migration, 3 handlers, 2 changed handlers, 1 query change.
- **Product**: 1 migration and 1 handler.
- **Storefront**: 3 pages and 1 page change. **Backoffice**: 2 pages and 1 page change.
- **Other files**: topology, gateway, compose, CI and e2e.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable, own data | ✅ | Order has its own folder, database, compose and CI. Order and Inventory talk only through messages. Order's cart and lists use its own copies of products, availability and users; no screen calls another service for data |
| II. Shared code via packages | ✅ | `Inventory.Contracts` 0.2.0 is additive; it is tagged after its pull request merges, with the owner's approval. No `Order.Contracts` until something consumes Order's events (R1) |
| III. Handlers hold logic | ✅ | The rules live in the entities: `Cart.Add`/`Set`, `Order.Confirm`/`Reject`/`Cancel`, `ProductStock.Reserve`/`Release`. Handlers orchestrate |
| IV. Transactions and messaging | ✅ | Commands and events go through the outbox; inbox and version checks make consumers idempotent; the placement key is stored with the order in the same transaction; cross-service consistency comes from messages, and the saga comes in phase 3 |
| V. Multi-tenancy | ✅ | Every table is `ITenantOwned`; another shop's order is 404, and so is another customer's |
| VI. Authorization | ✅ | Roles and customer permissions are defined in code; `EnsureAsync` runs first; ownership is checked in the handlers; the `canCancel` and `canPlaceOrder` flags; the no-roles route test with the lookups route checked for 401 |
| VII. Tests isolated | ✅ | Testcontainers; `e2e-test` with `order-db` on tmpfs |
| VIII. Docker | ✅ | Postgres from `POSTGRES_IMAGE`; no new image |
| IX, X | ✅ | No comments, no attribution |
| Lookups and seed data | ✅ | `order-status` in Order and `reservation-status` in Inventory, at fixed ids, seeded on start |
| Delivery (v1.8.0) | ✅ | 40 pull requests below, each one kind of change; migrations and Wolverine codegen in their own commits |

**Gate: PASS.** **Post-design re-check**: PASS.

## Pull requests

Each row is one branch `038-order/NN-step` from `master` and one pull request. Every pull request leaves the system working and its tests green. "Gen" marks a separate commit for generated code (migration or Wolverine codegen).

| # | Branch step | Kind | Content | Gen |
|---|---|---|---|---|
| 01 | `01-spec` | docs | spec, plan, research, data model, contracts, quickstart, tasks | |
| **Service skeleton** | | | | |
| 02 | `02-service-project` | service | `Order.slnx`, Api with `Program`, health, empty `OrderDbContext` and Wolverine store, test fixture, health and authentication tests | migration, codegen |
| 03 | `03-container` | deploy | `Dockerfile`, `compose.yaml`, `deploy/compose.yaml` include, `dev.env` user and password, e2e compose with tmpfs, `order.dead-letters` in the topology file | |
| 04 | `04-ci` | ci | `order.yml` (build, test, codegen guard, smoke start), `deploy.yml` and `e2e.yml` paths | |
| 05 | `05-gateway-route` | gateway | route `api-order`, cluster, route-table and forwarding tests | |
| **Users and roles** | | | | |
| 06 | `06-user-tables` | database | `local_users`, `role_assignments`, table tests | migration |
| 07 | `07-roles-route` | route | permissions, roles and customer permissions in code, permission provider, `GET /roles`, no-roles route test | codegen |
| 08 | `08-identity-events` | messaging | `TenantCreated` (first admin becomes Manager), `UserRegistered` (staff and customers), `UserDisabled`; the `order` queue and Identity bindings in the topology file | codegen |
| 09 | `09-role-assignment` | command | `PUT`/`DELETE /users/{id}/roles/{role}` | codegen |
| 10 | `10-access-tab` | UI (backoffice) | Order entry in `access-services.ts` | |
| **Lookups** | | | | |
| 11 | `11-lookup-tables` | database | lookup tables and seeding of `order-status` | migration |
| 12 | `12-lookups-route` | route | `GET /lookups/{typeCode}/values` | codegen |
| **Inventory reservations** | | | | |
| 13 | `13-inventory-contracts` | package (Inventory) | `Inventory.Contracts` 0.2.0 with the five records (R6), contracts package test; tag after merge | |
| 14 | `14-inventory-reservation-tables` | database (Inventory) | `product_stock.Reserved` with its check, `reservations`, `reservation_lines`, `reservation-status` lookup | migration |
| 15 | `15-inventory-availability-event` | messaging (Inventory) | receive and adjust also publish `ProductAvailabilityChanged`; key in the topology file | codegen |
| 16 | `16-inventory-reserve` | messaging (Inventory) | `ReserveStock` handler (locks in product order, all or nothing, R3, R4), `StockReserved`, `StockReservationRejected`, availability; concurrency and redelivery tests; command route in the topology file | codegen |
| 17 | `17-inventory-release` | messaging (Inventory) | `ReleaseReservation` handler, release-before-reserve rule, availability | codegen |
| 18 | `18-inventory-adjust-reserved` | command (Inventory) | adjustment refused below reserved (`stock-reserved`) | codegen |
| 19 | `19-inventory-stock-reserved` | query (Inventory) | `GET /stock` gains `reserved` and `available` | codegen |
| **Product availability** | | | | |
| 20 | `20-product-available-column` | database (Product) | `OnHand` renamed to `Available`, partial index renamed | migration |
| 21 | `21-product-availability-event` | messaging (Product) | Product consumes `ProductAvailabilityChanged` instead of `StockChanged`; binding switched in the topology file | codegen |
| **Order product copy** | | | | |
| 22 | `22-product-copy-table` | database | `product_copies` | migration |
| 23 | `23-product-events` | messaging | Order consumes the four Product events and `ProductAvailabilityChanged` with their version rules; bindings; README "Data ownership"; **dev reset afterwards, with the owner's approval** | codegen |
| **Cart** | | | | |
| 24 | `24-cart-tables` | database | `carts`, `cart_lines` | migration |
| 25 | `25-cart-query` | query | `GET /cart` | codegen |
| 26 | `26-cart-commands` | command | `POST /cart/lines`, `PUT`/`DELETE /cart/lines/{productId}`, currency and stock rules | codegen |
| **Orders** | | | | |
| 27 | `27-order-tables` | database | `order_numbers`, `orders`, `order_lines`, indexes | migration |
| 28 | `28-place-order` | command | `POST /orders` with `Idempotency-Key`, number, cart emptied, `ReserveStock` sent; placement race test | codegen |
| 29 | `29-reservation-replies` | messaging | `StockReserved` and `StockReservationRejected` handlers; bindings | codegen |
| 30 | `30-my-orders` | query | `GET /my/orders`, `GET /my/orders/{id}`, ownership tests, plan test | codegen |
| 31 | `31-staff-orders` | query | `GET /orders`, `GET /orders/{id}`, search and status filter, plan test | codegen |
| 32 | `32-cancel-order` | command | `POST /orders/{id}/cancel`, `ReleaseReservation` sent | codegen |
| **Storefront** | | | | |
| 33 | `33-storefront-add-to-cart` | UI (storefront) | Order API client, quantity and Add to cart on the product page, cart button with count | |
| 34 | `34-storefront-cart` | UI (storefront) | Cart page with quantities, remove, total, Place order | |
| 35 | `35-storefront-orders` | UI (storefront) | My orders with the shared table, order page with waiting refresh | |
| **Backoffice** | | | | |
| 36 | `36-backoffice-stock-reserved` | UI (backoffice) | Reserved and Available columns on Stock | |
| 37 | `37-backoffice-orders` | UI (backoffice) | Orders page with the shared table, status filter, menu entry | |
| 38 | `38-backoffice-order` | UI (backoffice) | order page with cancel confirmation | |
| **Checks and findings** | | | | |
| 39 | `39-order-e2e` | test | e2e for the quickstart flow: stock, cart, place, confirmed, cancel, available again; a rejected order | |
| 40 | `40-findings` | docs | findings in research R15, tasks marked done | |

**Order of work**: each group depends on the one before, and within a group the rows go in order. There are some exceptions:
- 10 can follow 07.
- 13–21 need only 01. They could start after 05, but they stay in order to keep the review simple.
- 33–38 follow the routes they call; 36 follows 19.

## Project Structure

### Documentation

```text
specs/038-order/
├── spec.md, plan.md, research.md, data-model.md, quickstart.md
├── contracts/http.md, contracts/events.md
├── checklists/requirements.md
└── tasks.md
```

### Source Code

```text
src/services/order/
├── Order.slnx, Directory.Build.props, Directory.Packages.props, nuget.config, codegen.env
├── Dockerfile, compose.yaml
├── Order.Api/
│   ├── Program.cs
│   ├── Authorization/                  OrderPermissions, OrderRoles, OrderPermissionProvider
│   ├── Ordering/                       lookups, errors, money
│   ├── Persistence/                    OrderDbContext, LocalUser, RoleAssignment, ProductCopy, Cart, CartLine,
│   │                                   OrderNumber, CustomerOrder, OrderLine, StartupTasks, UniqueViolationMapper, Migrations/
│   ├── Features/Roles, LocalUsers, Lookups, ProductCopies, Cart, Orders, MyOrders, Reservations
│   ├── Health/
│   └── Internal/Generated/
└── Order.Tests/

src/services/inventory/                 Reserved, Reservation, ReservationLine; Features/Reservations; Inventory.Contracts 0.2.0
src/services/product/                   Available; Features/Stock/OnAvailabilityChanged
src/gateway/                            api-order route
src/web/storefront/src/app/cart/, orders/, catalog/ (product page), frame/ (cart button), navigation.ts
src/web/backoffice/src/app/orders/, stock/ (columns), access/access-services.ts, shell/ (menu)
deploy/compose.yaml, deploy/dev.env, deploy/infra/rabbitmq/topology.json
tests/e2e/compose.e2e.yaml, tests/e2e/specs/order.spec.ts
.github/workflows/order.yml, deploy.yml, e2e.yml
```

**Structure Decision**: Order mirrors Inventory's layout (research R1). The order entity is `CustomerOrder`, because the `Order` type would clash with the `Order.*` namespace.

## Complexity Tracking

No deviations.
