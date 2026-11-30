# Contract: Product HTTP (027)

All routes are tenant routes unless marked otherwise. Through the gateway they are prefixed with `/api/product`.

**Order inside every handler**: the permission check, then validation, then loading the data, then the rules.

## Currencies and settings

| Route | Permission | Answer |
|---|---|---|
| `GET /currencies` | `products.view` | 200 `{ items: [{ code, name, minorUnits, isDefault, actions: { canRemove, canSetDefault } }], actions: { canAdd } }`, sorted by code |
| `POST /currencies`, body `{ code, name, minorUnits }` | `settings.manage` | 201. Bad code, name or decimals: 400. Already in the tenant's list: 409 `currency-exists` |
| `DELETE /currencies/{code}` | `settings.manage` | 204. Unknown: 404 `currency`. The default: 409 `currency-is-default`. Used by a product: 409 `currency-in-use` |
| `GET /settings` | `products.view` | 200 `{ defaultCurrency: "EUR", canChange }` |
| `PUT /settings/default-currency`, body `{ currency }` | `settings.manage` | 204. Not in the tenant's list: 400 `validation-failed` (`currency`). The same value: 204, no change |

**Flags**:
- `canRemove` needs `settings.manage`, and the currency must be neither the default nor used by any product.
- `canSetDefault` needs `settings.manage`, and the currency must not already be the default.

## Products

| Route | Permission | Answer |
|---|---|---|
| `GET /products?q=&status=active\|archived\|all&size=25&after=&includeTotal=false` | `products.view` | 200, as in "List shape" below. A bad cursor is 422 `invalid-cursor`; a bad size, status or q is 400 |
| `GET /products/{id:guid}` | `products.view` | 200 `ProductDetail`; unknown or another tenant's: 404 `product` |
| `POST /products`, body `{ sku, name, description?, price, currency? }` | `products.manage` | 201 `{ id }` with `Location`. Without a currency it uses the tenant's default. A currency not in the list is 400. Invalid fields are 400. A duplicate SKU is 409 `product-sku-taken`. The currency removed at the same moment: 409 `currency-unavailable` |
| `PUT /products/{id:guid}`, body `{ name, description?, price, currency, sku? }` | `products.manage` | 204. Archived: 409 `product-archived`. A different SKU: 422 `sku-immutable`. Invalid fields: 400. 404 as above |
| `POST /products/{id:guid}/archive` | `products.manage` | 204; already archived: 204 with no change |
| `POST /products/{id:guid}/restore` | `products.manage` | 204; already active: 204 with no change |

### List shape

```json
{
  "items": [
    {
      "id": "…",
      "sku": "TSHIRT-RED",
      "name": "Red T-shirt",
      "price": 19.9,
      "currency": "EUR",
      "status": "active",
      "actions": { "canEdit": true, "canArchive": true, "canRestore": false }
    }
  ],
  "nextCursor": "…",
  "total": 120,
  "actions": { "canCreate": true }
}
```

- `total` is present only when `includeTotal=true`.
- `nextCursor` is null on the last page.

### `ProductDetail`

The item fields, plus `description`, `createdAt` and `updatedAt`.

## Lookups (signed-in route)

`GET /lookups/{typeCode}/values`, as Identity's, for `product-status`.

## No-roles route test

Every tenant route above answers 403 to a staff user with no roles. The lookups route answers 401 without a token.
