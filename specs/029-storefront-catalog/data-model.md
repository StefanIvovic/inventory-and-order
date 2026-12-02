# Data Model: Storefront Catalog for Signed-in Customers

No schema change. The catalog reads 027's `products` table, active rows only.

## Product (server views)

```text
CatalogItem     { id, sku, name, price, currency }
CatalogList     { items: CatalogItem[], nextCursor, total? }
CatalogDetail   CatalogItem + { description }
ListCatalog     { q?, size = 25 (1–100), after?, includeTotal = false }
GetCatalogProduct { id }
```

- `price` is trimmed as on the staff views (`19.9`, not `19.9000`).
- `total` is present only when `includeTotal=true`.
- `nextCursor` is the same token as the staff list's and is null on the last page.

## Permissions

```text
product.catalog.view   "View the catalog"
customers (default)    { product.catalog.view }, unless disabled locally
product.administrator  all permissions, including product.catalog.view
product.viewer         product.roles.view, product.products.view, product.catalog.view
```

## Storefront (client types)

```text
CatalogItem, CatalogList, CatalogDetail   as above
CatalogListRequest { q, size, after, includeTotal }
ListState   = signed-out | loading | error | loaded
DetailState = signed-out | loading | not-available | error | loaded
```
