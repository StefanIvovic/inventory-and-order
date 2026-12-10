# HTTP contract: Inventory

All routes are under `/api/inventory/` at the gateway (the gateway strips the prefix). Tenant routes need a staff user with a tenant; customers and the platform admin get 403. Errors are problem details with a `code`.

## Roles (as Product 024, 026)

| Route | Permission | Answer |
|---|---|---|
| `GET /roles` | `inventory.roles.view` | catalogue with display names, `canAssign` |
| `PUT /users/{id:guid}/roles/{role}` | `inventory.roles.assign` | 204, idempotent |
| `DELETE /users/{id:guid}/roles/{role}` | `inventory.roles.assign` | 204, idempotent |

Same refusals as Product: unknown role 400, unknown or other-tenant or customer user 404, disabled user 409 `user-disabled`, removing one's own Manager role 409.

## Lookups

`GET /lookups/{typeCode}/values` — signed-in route (401 without a token), as Product's.

## Warehouses

| Route | Permission | Body / query | Answer |
|---|---|---|---|
| `GET /warehouses` | `warehouses.view` | `q`, `status` (`active`\|`inactive`\|`all`), `size`, `after`, `includeTotal` | `{ items: [{ id, code, name, address, status, actions: { canEdit, canDeactivate } }], nextCursor, total?, actions: { canCreate } }`, as Product's list. A bad cursor is 422 `invalid-cursor`; a bad size, status or q is 400 |
| `GET /warehouses/{id:guid}` | `warehouses.view` | | the item |
| `POST /warehouses` | `warehouses.manage` | `{ code, name, address }` | 201 with the item |
| `PUT /warehouses/{id:guid}` | `warehouses.manage` | `{ name, address, code? }` | 200; a different `code` is 422 `code-immutable` |
| `POST /warehouses/{id:guid}/deactivate` | `warehouses.manage` | | 204; repeat is a no-op |

Errors: 409 `warehouse-code-taken`, 409 `warehouse-inactive` (edit of an inactive warehouse), 422 `warehouse-has-stock`, 404 `not-found`.

## Stock

| Route | Permission | Body / query | Answer |
|---|---|---|---|
| `GET /stock` | `stock.view` | `q`, `warehouseId`, `size`, `after`, `includeTotal` | `{ items: [{ productId, sku, productName, warehouseId, warehouseCode, onHand, actions: { canAdjust } }], nextCursor, total?, actions: { canReceive } }`, as Product's list. Ordered by SKU, then warehouse code; `q` is a prefix of the SKU or the product name; `canAdjust` is false in an inactive warehouse. A bad cursor is 422 `invalid-cursor`; a bad size or q is 400 |
| `GET /stock/{productId:guid}/{warehouseId:guid}/entries` | `stock.view` | `size`, `after` | `{ items: [{ id, at, kind, quantity, reason?, onHandAfter, userEmail }], nextCursor }`, newest first; `kind` and `reason` are lookup codes, `reason` is left out for receipts, `userEmail` is null when Inventory doesn't know the user's email. 404 when the product has no stock row in that warehouse (or either belongs to another tenant). A bad cursor is 422 `invalid-cursor`; a bad size is 400 |
| `POST /stock/receipts` | `stock.manage` | header `Idempotency-Key`; `{ productId, warehouseId, quantity }` | 201 `{ entryId, onHand }`; a repeat with the same key and body is 200 with the same answer |
| `POST /stock/adjustments` | `stock.manage` | header `Idempotency-Key`; `{ productId, warehouseId, quantity, reason }` | as receipts |

Errors:

| Code | Status | When |
|---|---|---|
| `not-found` (product) | 404 | product unknown to Inventory (yet) or of another tenant |
| `not-found` (warehouse) | 404 | warehouse unknown or of another tenant |
| `product-archived` | 409 | receiving for an archived product |
| `warehouse-inactive` | 409 | receiving into or adjusting in an inactive warehouse |
| `stock-below-zero` | 422 | an adjustment that would leave on-hand below zero |
| `idempotency-key-missing` | 400 | no or malformed `Idempotency-Key` |
| `idempotency-key-reused` | 422 | the key was used with a different body |
| `validation-failed` | 400 | quantity zero, fractional, received ≤ 0, unknown reason |
| `invalid-cursor` | 422 | malformed `after` |

## Product (changed)

`GET /catalog/products` and `GET /catalog/products/{id}` (029) return only products with `OnHand > 0`; others are 404 on the detail. Staff routes are unchanged.
