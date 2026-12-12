# Data model: Shared backoffice data table

No database change in any service. The new shapes are request and response fields ([contracts/list-routes.md](contracts/list-routes.md)) and the backoffice's table model ([contracts/data-table.md](contracts/data-table.md)).

## Backoffice

| Type | Fields | Rules |
|---|---|---|
| `DataRequest<TFilters>` | `q`, `filters`, `size`, `after`, `includeTotal` | `q` trimmed; `size` ∈ {10, 25, 50}; `includeTotal` only when `after` is null and the request is new |
| `DataPage<TItem>` | `items`, `nextCursor`, `total?` | `nextCursor` null on the last page |
| `Column` | `key`, `header`, `template?` | keys unique within a table |
| `KeysetPager` | `cursors`, `index`, `size`, `total`, `cache` | `cursors[0]` is null; the cache key is the request without `includeTotal`; cleared on restart and reload |

Table states: `loading` → `loaded` | `empty` | `no-access` | `error`. `error` → `loading` on Try again. Any search, filter or size change → `loading` at page 1. `invalid-cursor` → `loading` at page 1.

## Services

| Service | Query record | New fields | Response record | New fields |
|---|---|---|---|---|
| Identity | `ListStaff` | `IncludeTotal` | `StaffList` | `Total` (written only when set) |
| Product | `ListStaff` | `IncludeTotal` | `StaffList` | `Total` |
| Product | `ListCurrencies` | `Q`, `Size`, `After`, `IncludeTotal` | `CurrencyList` | `NextCursor`, `Total`, `DefaultCurrency` |
| Inventory | `ListStaff` | `IncludeTotal` | `StaffList` | `Total` |
| Inventory | `ListStockEntries` | `Q`, `Kind`, `Reason`, `IncludeTotal` | `StockEntryList` | `Total` |

`ListCurrencies` gets a validator (size 1–100, `q` ≤ 100) and a `CurrencyCursor` (last code) beside the other cursors in `Features/Currencies/`. `ListStockEntries` validates `kind` and `reason` against its lookup definitions.
