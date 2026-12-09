# Data model: Inventory product search

No schema change. The search reads the existing `product_copies` table from feature 030:

| Column | Use in the search |
|---|---|
| `TenantId` | tenant filter; first column of both indexes |
| `ProductId` | returned as `id` |
| `Sku` | returned as `sku` |
| `NormalizedSku` | prefix match, order, cursor; index `(TenantId, NormalizedSku)` unique |
| `Name` | returned as `name` |
| `NormalizedName` | prefix match; index `(TenantId, NormalizedName)` |
| `IsActive` | only `true` rows are returned |
| `Version` | not read; keeps late events from overwriting newer values (030 research R4) |

## Views

- `ProductMatch(Guid Id, string Sku, string Name)`
- `ProductMatchList(IReadOnlyList<ProductMatch> Items, string? NextCursor)`
- `ProductCopyCursor(string Sku)`: the last normalized SKU of a page, Base64Url JSON like `StockCursor`. A malformed value is 422 `invalid-cursor`.
