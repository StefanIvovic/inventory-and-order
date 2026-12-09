# HTTP contract: Inventory product search

Through the gateway at `/api/inventory`, as the other Inventory routes.

| Route | Permission | Input | Answer |
|---|---|---|---|
| `GET /products` | `stock.view` | `q`, `size` (1–100, default 10), `after` | `{ items: [{ id, sku, name }], nextCursor }`. Active products only, ordered by SKU; `q` is a prefix of the SKU or the name, ignoring case; empty `q` lists all. `nextCursor` is null on the last page |

Errors:

| Code | Status | When |
|---|---|---|
| `permission-denied` | 403 | the user has no Inventory role |
| `validation-failed` | 400 | `size` outside 1–100, or `q` longer than 200 characters |
| `invalid-cursor` | 422 | malformed `after` |

## Backoffice

The Receive stock dialog calls `GET /api/inventory/products` and no longer calls `/api/product/products`.
