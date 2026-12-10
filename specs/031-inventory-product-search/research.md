# Research: Inventory product search

## R1. Where the search reads from

- **Decision**: Inventory's own `product_copies` table (feature 030), kept in step by Product's `ProductCreated`, `ProductUpdated`, `ProductArchived` and `ProductRestored` events with the version rule (030 research R4).
- **Rationale**: a screen must not call another service's API for data (owner decision of 2026-12-09); then only Inventory's roles apply. The copy already has the product id, SKU, name, active flag and upper-case normalized SKU and name, and it is what the receipt itself is checked against, so the search and the save agree.
- **Alternatives**: keep calling Product's staff list (rejected: needs a Product role, the problem this feature removes); a service-to-service call from Inventory to Product (rejected: constitution I forbids chains, and Inventory would then depend on Product being up).

## R2. Matching, order and paging

- **Decision**: active rows only (`IsActive`). Empty `q` lists them all. Otherwise `q` is normalized like the Stock search (`Warehouse.Normalize`) and matched as a prefix of `NormalizedSku` or `NormalizedName`. Order is `NormalizedSku`, unique per tenant, so the cursor is the last normalized SKU. As in the Stock list (030 research R8), the page is a `UNION` of a SKU branch and a name branch, each keyset-limited to `size + 1`, then sorted by SKU and cut to `size + 1`. Size 10 by default, 1–100. The answer has no total.
- **Rationale**: the same matching as the Stock and Warehouses pages. The SKU branch is an index range on `(TenantId, NormalizedSku)`, and the name branch an index range on `(TenantId, NormalizedName)`, so no sequential scan. A picker needs no total.
- **Archived rows**: they are filtered inside the index ranges. No partial index is added: archived products are expected to be a small share. The plan test seeds 1 in 10 as archived and must still show index ranges and a deep page at most twice the first page's blocks. If it fails, a partial index on active rows goes in its own database pull request.
- **Alternatives**: `ILIKE '%q%'` on the name (rejected: no index use; trigram search is a separate follow-up for every list); one `OR` across both columns (rejected in 030 R8: Postgres walks the whole SKU index).

## R3. Who may search

- **Decision**: `inventory.stock.view`, which Viewer, Operator and Manager all have. No action flags in the answer.
- **Rationale**: the search shows only SKUs and names that the Stock page already shows to the same users (spec assumption). Receiving stays guarded by `inventory.stock.manage` on the receipt and by `canReceive` on the stock list. The search offers no action on its items, so it has no flags to give, as with the lookups route.
- **Alternatives**: `inventory.stock.manage` (rejected: would tie a read to a write permission and hide nothing new).

## R4. The receive dialog

- **Decision**: a `ProductSearchApi` in `stock/` calls `GET /api/inventory/products` with `q`, `size=10` and `after`. The dialog keeps explicit search (Enter or the button) and its product select, and shows **More products** when the answer has a `nextCursor`, adding the next page to the select. With no match it says "No active product matches. A product created moments ago can take a few seconds to appear." A failed search says "Products could not be searched." as today.
- **Rationale**: the smallest change to a dialog users already know; the message explains the only visible effect of the copy's delay.
- **Alternatives**: an autocomplete that searches while typing (rejected: searches run only on Enter or the button).

## R5. Findings from the implementation

- **Search cost**: at 100,000 products, 1 in 10 archived, every page uses the existing indexes, so no partial index was needed. Postgres answers a common name prefix by walking the SKU index and filtering on the name. If all the matching names sit far along the SKU order, a page walks the rows in between: 8,000 rows cost 137 blocks and under 2 ms. The plan test spreads the names over the SKUs, as real ones are.
- **Menu**: the backoffice shows every menu entry to all staff, whatever their roles in each service. An Operator still sees Products; the Product service refuses the list with 403. The end-to-end test checks the 403 instead of the menu.
- **Assigning Inventory roles**: no backoffice screen does it yet. The Roles dialog on the Users page covers Identity's roles only, so Inventory and Product roles are given through their APIs (`PUT /api/inventory/users/{id}/roles/{role}`). The end-to-end test does the same.
- **Dialog focus in e2e**: a dialog moves the focus to its first field when it finishes opening, so a test must wait for that before filling it.
