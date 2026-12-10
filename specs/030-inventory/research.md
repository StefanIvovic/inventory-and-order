# Research: Inventory

Checked on 2026-12-02 against the repository: Product after 029 (`Program.cs`, `Persistence/`, `Features/`, `Catalog/ProductEvents.cs`, migrations `Initial`, `LocalUsers`, `Catalog`), the 024, 026 and 027 plans and research, `deploy/infra/rabbitmq/topology.json`, `deploy/dev.env` (`INVENTORY_DB_PORT=5403` already reserved), the backoffice shell (every staff user sees every menu entry; pages handle 403) and the constitution v1.8.0.

## R1. Inventory mirrors Product's layout

- **Decision**: `src/services/inventory/` copies Product's structure: `Inventory.slnx`, `Inventory.Api` (vertical slices in `Features/`), `Inventory.Contracts` (packable, MinVer prefix `inventory-contracts/v`), `Inventory.Tests`, `Dockerfile`, `compose.yaml`, `codegen.env`, `Directory.Packages.props` pinned to BuildingBlocks 0.7.0 and Identity.Contracts 0.2.0.
- **Rationale**: Product proved every piece (codegen guard, no-roles test, topology, dead letters, lookups) in 024–029. No BuildingBlocks change is needed.
- **Alternatives**: a shared service template package. Rejected: two services don't justify it, and constitution II keeps shared code to infrastructure.

## R2. Serializing stock changes

- **Decision**: every receive and adjust locks one row per product, `product_stock` (`TenantId`, `ProductId`), with `SELECT … FOR UPDATE` inside the handler's transaction, then updates the warehouse's `stock_levels` row, the product's total and its version, and inserts the entry. A missing `product_stock` or `stock_levels` row is created first with `INSERT … ON CONFLICT DO NOTHING`.
- **Warehouse races**: receive and adjust also take `FOR SHARE` on the warehouse row; deactivate takes `FOR UPDATE` on it before checking that its stock is zero. A deactivation and a receipt that race therefore never leave stock in an inactive warehouse. Adjusting in an inactive warehouse is refused (`warehouse-inactive`), since it holds nothing.
- **Rationale**: locking per product serializes every change that affects the product's total, so the total, the per-warehouse on-hand and the event version (R4) are always consistent, and the "not below zero" rule is checked against committed data. Contention is per product, which is acceptable for manual stock entry.
- **Verify first**: the lock needs Wolverine's EF transaction to be open when the handler queries. The first test of the receive PR runs two concurrent receipts for the same product and asserts the sum; if Wolverine opens the transaction only at `SaveChanges`, the handler switches the middleware to eager transactions for these endpoints. Recorded in R13 when implemented.
- **Alternatives**: optimistic concurrency on `stock_levels` (rejected: HTTP requests aren't retried by Wolverine's message retry policies, so users would see conflicts); one atomic `UPDATE … SET on_hand = on_hand + @q WHERE on_hand + @q >= 0` (rejected: doesn't give a consistent product total and version without the same lock).

## R3. Retry-safe receive and adjust (FR-013)

- **Decision**: receive and adjust require an `Idempotency-Key` header (a UUID the client generates once per submission and reuses on retry). It is stored on the entry with a unique index (`TenantId`, `IdempotencyKey`). A repeat with the same key and the same body answers the original entry with 200; the same key with a different body is 422 `idempotency-key-reused`. A race between two identical submissions ends in the unique violation, which the mapper turns into the original answer by re-reading it.
- **Rationale**: constitution IV requires HTTP idempotency keys stored in PostgreSQL in the same transaction as the operation; the entry row is that record.
- **Alternatives**: a separate idempotency table (rejected: the entry already is the record); client-generated entry ids (rejected: same effect, but mixes identity with retry semantics).

## R4. Ordering of events

- **Problem**: Product's events carry no version, and Wolverine doesn't guarantee order between redeliveries, so "archived" may be applied after a later "restored" (FR-008). The same holds for Inventory's stock events in Product (FR-016).
- **Decision**:
  - **Product events**: `Product.Contracts` 0.2.0 adds `Version` (long) to the four events, an additive change (constitution II). Product's `products` table gets a `Version` column, incremented on every change that publishes an event. Inventory applies an event only if its version is newer than the copy's; an older one is acknowledged and ignored.
  - **Stock events**: `product_stock.Version` is incremented under the R2 lock on every change, and `StockChanged` carries it. Product applies a stock event only if its version is newer.
- **Rationale**: a per-entity version is the smallest change that makes consumers order-independent and idempotent.
- **Alternatives**: sequential listeners (rejected: order is still lost on redelivery and dead-letter replays); timestamps (rejected: clock ties and skew).

## R5. Product copy in Inventory

- **Decision**: `product_copies` (`TenantId`, `ProductId`, `Sku`, `NormalizedSku`, `Name`, `NormalizedName`, `IsActive`, `Version`), upserted from the four Product events. Receive needs an active copy; adjust needs any copy.
- **Late events**: right after a product is created, Inventory may not have the copy yet. Receive answers 404 `not-found`; the add-product screen retries (R11).

## R6. Lookups

Inventory adds `BuildingBlocks.Lookups` 0.7.0 with three types at fixed ids, seeded on start:

| Type | Values |
|---|---|
| `warehouse-status` | `active`, `inactive` |
| `stock-entry-kind` | `received`, `adjusted` |
| `adjustment-reason` | `damaged`, `lost`, `count-correction`, `other` |

`GET /lookups/{typeCode}/values` is a signed-in route copied from Product.

## R7. Permissions and roles

| Permission | Display name |
|---|---|
| `inventory.roles.view` | View Inventory roles |
| `inventory.roles.assign` | Assign Inventory roles |
| `inventory.warehouses.view` | View warehouses |
| `inventory.warehouses.manage` | Manage warehouses |
| `inventory.stock.view` | View stock |
| `inventory.stock.manage` | Receive and adjust stock |

- **Viewer**: `warehouses.view`, `stock.view` (the owner's wording: sees warehouses and stock; unlike Product's Viewer, no `roles.view`).
- **Operator**: Viewer plus `stock.manage`.
- **Manager**: every permission. A new tenant's first admin gets Manager (as Product's 026).

## R8. Lists

All lists follow 027's keyset paging: `size` 1–100 (default 25), `after` cursor (base64url JSON; malformed is 422 `invalid-cursor`), `includeTotal`, prefix search on normalized values in collation `C`.

- **Warehouses**: keyset on `NormalizedCode`; `q` on code or name; `status` filter (`active` default, `inactive`, `all`).
- **Stock**: keyset on (`NormalizedSku`, `NormalizedWarehouseCode`), both denormalized onto `stock_levels` so the page is one index range; `q` on SKU or product name (name through `product_copies`); optional `warehouseId`. Rows with on-hand 0 are listed (they have history).
- **History**: keyset on `stock_entries.Sequence` (bigint identity) descending, for one product and warehouse.
- **Plan test**: as 027, at 100,000 stock rows, for the stock list without filter, with a warehouse and with a SKU prefix.

## R9. Integration event `StockChanged`

- **Identity**: `inventory.stock-changed.v1`, in `Inventory.Contracts` 0.1.0, published to the new topic exchange `inventory.events`.
- **Fields**: `TenantId`, `ProductId`, `Sku`, `WarehouseId`, `WarehouseCode`, `EntryId`, `WarehouseOnHand`, `ProductOnHand`, `Version`.
- **Rationale**: Product needs only `ProductOnHand > 0` and `Version`; the other fields let later consumers (Order, Reporting) avoid a second event.

## R10. Product's availability

- **Decision**: `products` gets `OnHand` (bigint, default 0) and `StockVersion` (bigint, default 0), set from `StockChanged` when its version is newer. The customer catalog list and detail add `OnHand > 0`. A new partial index (`TenantId`, `StatusId`, `NormalizedSku`) `WHERE OnHand > 0` serves the catalog; the existing `ix_products_tenant_status_sku` stays for the staff list. 027's plan test gets a catalog case.
- **Rationale**: storing the number (not only a flag) costs nothing and gives staff screens a later option to show it.
- **Customers**: no change to the routes' shape (029); out-of-stock products are 404 like archived ones.

## R11. Add product with first stock (FR-019)

- **Decision**: the backoffice product dialog gets an optional section (warehouse and quantity) shown when the Products screen says `canCreate` and Inventory's stock screen flag `canReceive` is true. On save it creates the product, then posts the receipt with one `Idempotency-Key`. On 404 `product` it retries every 500 ms for up to 5 seconds, then shows "The product was created without stock" with a Retry button that reuses the same key.
- **Rationale**: no service-to-service chain (constitution I); the key keeps retries from recording stock twice.

## R12. Topology and the dev stack

- **Topology file** gains: `inventory.events` (topic), `inventory.dead-letters` (fanout) and its queue, the `inventory` queue with bindings for `identity.tenant-created.v1`, `identity.user-registered.v1`, `identity.user-disabled.v1` and the four `product.product-*.v1` keys, and on the `product` queue a binding for `inventory.stock-changed.v1`.
- **Dev reset**: Inventory's queue doesn't exist before its PR, so earlier Identity and Product messages are not replayed (no backfill, 025). After the PR that subscribes Inventory to Product's events merges, the dev stack is reset once, with the owner's approval.

## R13. Findings from implementing

- **Transaction mode (R2, phase 22)**: Wolverine's EF transaction middleware opens the transaction before the handler runs (the generated code calls `BeginTransactionAsync` ahead of `Handle`), so `FOR SHARE` and `FOR UPDATE` taken in the handler hold until commit. No change to eager transactions was needed. `StockConcurrencyTests` (20 concurrent receipts across two warehouses) passes: each level equals the sum of its entries and its latest `OnHandAfter`, and the product total equals the sum of its levels, with `Version` 20.
- **Idempotency races (R3)**: the handler checks the key again after taking the product lock, so two identical submissions serialize on that lock and the second answers the first entry (200) without reaching the unique index. The same key used for a different product at the same time still ends in the unique violation on `ux_stock_entries_tenant_key`, which the mapper answers as 422 `idempotency-key-reused`.
- **Fractional quantities**: a JSON number that doesn't fit `long` fails model binding with a 400 that has no `code`. The request body therefore takes `quantity` as a decimal and the validator requires a whole number, so a fractional quantity is 400 `validation-failed` on `quantity`, as the contract says.
- **Stock search (R8, phase 25)**: `q` matches the SKU on `stock_levels` or the name on `product_copies`. One `OR` across the join made Postgres walk the whole SKU index and test each row (160,000 blocks for a SKU prefix whose matches start 40,000 rows in). The list therefore pages a `UNION` of a SKU branch and a name branch, each keyset-limited: the SKU branch is an index range on `stock_levels`, and the name branch needs an index on `product_copies` (`TenantId`, `NormalizedName`), added in its own database PR (25a). Each page then stays under 400 blocks at 100,000 rows.
- **Event retries (found in phase 30)**: Identity sends `TenantCreated` and `UserRegistered` for a new tenant's admin together, and Inventory handles them in parallel. Both handlers can try to add the same local user; the loser's save fails with a unique violation. Product retries a message whose save fails (`DbUpdateException`, cooldown 50 ms, 250 ms, 1 s), and on the retry the user exists and the role is added. Inventory lacked that policy, so the demo tenant's `TenantCreated` went to the error queue and the admin never became a manager. Inventory now has the same retry policy.
- **Product picker in the receive dialog (phase 35)**: Inventory has no product list of its own, so the receive dialog searches Product's staff list (`/api/product/products?status=active`). A user who receives stock therefore needs a Product role as well as Inventory's Operator; without one the dialog says "Products could not be searched." An Inventory product search would remove that need, if wanted.
- **First stock (R11, phase 37)**: Inventory learns of a new product from Product's event, so a receipt posted right after the create can get 404 `not-found`. The dialog retries it every 500 ms for up to 5 s with the same key. When that still fails, it says the product exists without stock and offers to retry receiving only.
- **Holding stock (phase 38)**: a warehouse holds stock while one of its levels is above 0. After the quickstart's step 5 `MAIN` is empty and could be deactivated, so step 6 now receives 1 unit first. `tests/e2e/specs/inventory.spec.ts` follows the steps, including that step, and checks the storefront within 5 s after receiving and after adjusting to 0; `./scripts/e2e.ps1` passes and leaves no `e2e-test` containers, volumes or networks.
