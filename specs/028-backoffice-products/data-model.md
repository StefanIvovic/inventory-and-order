# Data Model: Backoffice Products and Currencies Pages

These are client-side types only; the server is unchanged. They mirror 027's `contracts/http.md`.

## `products-api.ts`

```text
ProductActions   { canEdit, canArchive, canRestore }
ProductItem      { id, sku, name, price, currency, status, actions }
ProductList      { items, nextCursor, total?, actions: { canCreate } }
ProductDetail    ProductItem + { description, createdAt, updatedAt }
ProductListRequest { q, status ('active' | 'archived' | 'all'), size, after, includeTotal }
ProductInput     { sku, name, description, price, currency }    create
ProductChange    { name, description, price, currency }         update
```

## `currencies-api.ts`

```text
CurrencyItem     { code, name, minorUnits, isDefault, actions: { canRemove, canSetDefault } }
CurrencyList     { items, actions: { canAdd } }
NewCurrency      { code, name, minorUnits }
```

## Page state

```text
PageState = not-available | no-access | loading | error | loaded
```

- `not-available` is the platform admin.
- `no-access` is a 403 from the list request.
