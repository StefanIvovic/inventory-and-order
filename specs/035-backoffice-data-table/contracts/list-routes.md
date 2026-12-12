# Contract: list route changes

All changes are additive: a caller that sends none of the new parameters gets the same fields as before. The exception is `/currencies` without `size`, which now returns the first 25 currencies instead of all of them (research R6). Errors use the existing problem details: 422 `validation-failed` for a bad parameter, 422 `invalid-cursor` for a bad `after`, 403 `permission-denied`.

## Identity, Product, Inventory: `GET /staff`

| Parameter | Type | Rule | New |
|---|---|---|---|
| `q` | string | email prefix, ≤ 256 | |
| `role` | string | the service's tenant role | |
| `size` | int | 1–100, default 25 | |
| `after` | string | cursor from `nextCursor` | |
| `includeTotal` | bool | default false | ✅ |

Response `StaffList`:

```json
{ "items": [ { "id": "…", "email": "a@x", "roles": ["product.viewer"], "actions": { "canAssignRoles": true } } ],
  "nextCursor": "…",
  "total": 312 }
```

`total` is present only when `includeTotal=true`, and counts every row that matches `q` and `role`.

## Product: `GET /currencies`

| Parameter | Type | Rule | New |
|---|---|---|---|
| `q` | string | code or name prefix, ignoring case, ≤ 100 | ✅ |
| `size` | int | 1–100, default 25 | ✅ |
| `after` | string | cursor from `nextCursor` | ✅ |
| `includeTotal` | bool | default false | ✅ |

Response `CurrencyList`:

```json
{ "items": [ { "code": "EUR", "name": "Euro", "minorUnits": 2, "isDefault": true, "actions": { "canRemove": false, "canSetDefault": false } } ],
  "nextCursor": "…",
  "total": 2,
  "defaultCurrency": { "code": "EUR", "name": "Euro" },
  "actions": { "canAdd": true } }
```

Ordered by code. `defaultCurrency` is the tenant's default whatever the search and page, or null if the tenant has none.

## Inventory: `GET /stock/{productId}/{warehouseId}/entries`

| Parameter | Type | Rule | New |
|---|---|---|---|
| `q` | string | email prefix of the user who made the entry, ≤ 256 | ✅ |
| `kind` | string | a `stock-entry-kind` code | ✅ |
| `reason` | string | an `adjustment-reason` code | ✅ |
| `size` | int | 1–100, default 25 | |
| `after` | string | cursor from `nextCursor` | |
| `includeTotal` | bool | default false | ✅ |

Response `StockEntryList`:

```json
{ "items": [ { "id": "…", "at": "2026-12-12T10:00:00Z", "kind": "adjusted", "quantity": -2, "reason": "damaged", "onHandAfter": 8, "userEmail": "op@x" } ],
  "nextCursor": "…",
  "total": 41 }
```

Newest first. 404 `not-found` when the product has no stock level in that warehouse, as today.
