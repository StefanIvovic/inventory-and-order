# Contract: Product catalog HTTP (029)

Tenant routes, added beside 027's `contracts/http.md`. Through the gateway they are prefixed with `/api/product`.

**Order inside every handler**: the permission check, then validation, then loading the data.

| Route | Permission | Answer |
|---|---|---|
| `GET /catalog/products?q=&size=25&after=&includeTotal=false` | `product.catalog.view` | 200, as in "List shape" below. A bad cursor is 422 `invalid-cursor`; a bad size or q is 400 |
| `GET /catalog/products/{id:guid}` | `product.catalog.view` | 200 `CatalogDetail`; archived, unknown or another tenant's: 404 `not-found` ("The requested product was not found.") |

**Who has `product.catalog.view`**:
- every customer of the tenant, unless Product knows them as disabled;
- staff with `product.administrator` or `product.viewer`.

A staff user with no roles gets 403, as does the platform admin. Customers still get 403 on every route in 027's contract and on the roles routes.

## List shape

```json
{
  "items": [
    { "id": "…", "sku": "TSHIRT-RED", "name": "Red T-shirt", "price": 19.9, "currency": "EUR" }
  ],
  "nextCursor": "…",
  "total": 120
}
```

- Only active products, sorted by SKU; `q` matches a prefix of the SKU or the name, ignoring case.
- `total` is present only when `includeTotal=true`.
- `nextCursor` is null on the last page.
- There are no action flags and no status.

## `CatalogDetail`

The item fields, plus `description` (string or null).

## No-roles route test

Both routes join the list of tenant routes that answer 403 to a staff user with no roles.
