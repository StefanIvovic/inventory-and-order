# Research: Shared backoffice data table

## R1. Today's eight tables

| Table | File | Lines | Search | Filters | Paging | Total |
|---|---|---|---|---|---|---|
| Users | `users/users-page.ts` | 414 | email prefix | Status (lookup), Role | keyset, cache, prefetch | yes |
| Tenants | `tenants/tenants-page.ts` | 300 | slug or name prefix | none | keyset, cache, prefetch | yes |
| Products | `products/products-page.ts` | 414 | SKU or name prefix | Status (lookup) | keyset, cache, prefetch | yes |
| Warehouses | `warehouses/warehouses-page.ts` | 410 | code or name prefix | Status (lookup) | keyset, cache, prefetch | yes |
| Stock | `stock/stock-page.ts` | 413 | SKU or name prefix | Warehouse | keyset, cache, prefetch | yes |
| Currencies | `currencies/currencies-page.ts` | 184 | none | none | none, whole list | no |
| Access staff list (per tab) | `access/staff-roles-list.ts` | 219 | email prefix | Role | keyset, fixed 25, no cache | no |
| Stock history dialog | `stock/stock-history.ts` | 173 | none | none | Load more | no |

2,527 lines in all. The five fully paged pages share the same members almost line for line: `cursors`, `cache`, `generation`, `restart`, `resetPaging`, `open`, `show`, `prefetch`, `request`, `key`, `range`.

## R2. Loading with `rxResource`

**Decision**: the table loads pages with `rxResource` (Angular 22.3, `@publicApi 22.0`). Its params are the current request (search, filters, size, paging position, whether to include the total); its stream calls the page's load function, or returns a page from the cache.

**Rationale**: the project prefers the current recommended API. A resource aborts the outstanding load when its params change (angular.dev, Resource guide), which replaces the hand-written `generation` counter on every page. `reload()` reloads the current page and keeps the shown value (status `reloading`).

**What the docs say, and what follows from it** (angular.dev/guide/signals/resource, angular.dev/ecosystem/rxjs-interop, read 2026-12-12):

- After a params change, status is `loading` and `value()` is `undefined`. The table keeps the last page on screen with a `linkedSignal` over the resource value, so rows don't blank between pages. The global loading bar from feature 022 still shows the wait, and Previous and Next are disabled while status is `loading`.
- On a failed load, status is `error`, `value()` throws, and `error()` holds the error. The table reads `hasValue()` first. `error()` is a 403 → no access; `invalid-cursor` → start from page 1; anything else → error with Try again.
- The docs don't state outright that `rxResource` unsubscribes the superseded Observable. A unit test proves that an older response is never shown (spec US1 scenario 8), whatever the mechanism.

**Alternatives**: keep the generation counter in a plain service (works, but it is the hand-written copy the feature removes); `httpResource` (it builds the request itself, but pages already have typed API clients with `background` options and parameter rules, and the table must not know URLs).

## R3. How a page describes its table

**Decision**: a standalone `app-data-table` component with a typed `DataSource<TFilters, TItem>` input, column directives in its content, and projected filter fields.

- `load(request, options)` returns `Observable<DataPage<TItem>>`, where `request` is `{ q, filters, size, after, includeTotal }` and `options` is `{ background }`. Each page wraps its own API client, so URLs, parameter names (`status`, `role`, `warehouseId`) and the `BACKGROUND` token stay where they are.
- Columns are `<ng-template appColumn="email" header="Email" let-user>` children, read with a `contentChildren` signal query. A column without a template shows `row[key]`. The table builds `matColumnDef`s in a loop, so Material's table, sort of rows and styles stay as they are. `appActions` marks the actions column.
- Filter fields are projected into the filters card next to the search box (`<ng-content select="[filters]">`), so Users keeps `app-lookup-select`, Stock keeps its Warehouse select, and the table holds no lists (FR-013).
- Filters are a `model<TFilters>()` the page binds two ways. The page's fields write to it; the table restarts when it changes; Clear filters sets it back to the page's `defaults` input and empties the search.
- Search text is a `model<string>()` too, so the Access page can keep one search across its tabs.
- Text comes from a `noun` input ("users") with defaults for every message ("Loading users", "You don't have access to users.", "Users could not be loaded.", "No users match these filters.", "of 312 users"), and an input per message where a page words it differently today (Tenants "No tenants match this search.", Stock "No stock matches these filters." and "rows", Access's "Nobody matches…" and "staff", history's "No entries yet.").
- The page calls `restart()` (page 1, new total) or `reload()` (current page) on the table, through `viewChild`.
- `appearance="dialog"` drops the cards and fits the dialog for stock history.
- An optional `prepare` input (an Observable) is loaded together with the first page. The table shows the error state if either fails, and Try again retries both. Users needs it for roles and statuses (spec US3 scenario 4).

**Alternatives**: a column config array with cell functions (no place for buttons and pipes without templates); a headless store that each page renders itself (rejected by the owner: "component renders it all").

## R4. Paging rules move into one class

**Decision**: the cursor stack, page cache keyed by request, background prefetch of the next cursor, "total only with page 1", and the range text move into a `KeysetPager` that the table owns, with unit tests that replace the paging tests on each page. Sizes 10/25/50, default 25 (owner decision of 023).

## R5. Access staff lists: total (Identity, Product, Inventory)

**Decision**: `GET /staff` gains `includeTotal` (default false), and `StaffList` gains `total`, written only when asked (`JsonIgnore WhenWritingNull`), as on `/users` and `/products`.

- Identity counts the filtered query before paging, like `ListUsersHandler`.
- Product and Inventory page staff with an email first, then staff without one (when there's no search). Their total is the count of the filtered staff when there's no search, or of staff whose email starts with the search text when there is one.
- The change is additive. Existing callers that don't ask get the same body.
- The slow total on a 2-million-row staff list stays the open follow-up of 019.

## R6. Currencies: search and paging (Product)

**Decision**: `GET /currencies` gains `q`, `size` (1–100, default 25), `after` and `includeTotal`. `q` matches the code or the name, starting with the text, ignoring case. The order is by code, and the cursor is the last code (`invalid-cursor` 422 like the other lists). The list also gains `defaultCurrency` (`{ code, name }`, or null), so the product form can start on it without loading every currency.

- Codes are three capital letters. A tenant has a handful of currencies, and the table is keyed by tenant and code, so no new index or column is needed. The name match uses `upper(Name) LIKE upper(@q) || '%'`, with the search text's `%`, `_` and `\` escaped.
- Today, `/currencies` without parameters returns every currency. After the change it returns the first 25. The product form and the Currencies page are the only callers. Dev and e2e shops have 2 currencies, so nothing changes for them between the Product PR and the pages PR.

**Product form currency choice**: `app-lookup-select` gains an optional `source` input, a function that loads one page of `{ code, name }` options for a search. The default stays the lookups API. The product form passes a source over `/currencies`, and starts on `defaultCurrency`. Search there is explicit, pages are 50, as for every lookup select (021).

**Alternatives**: keep returning every currency when `size` is missing (breaks "never return everything at once", owner decision of 019); a fixed cap of 100 (a shop could pass it).

## R7. Stock history: search, filters and total (Inventory)

**Decision**: `GET /stock/{productId}/{warehouseId}/entries` gains `q` (the email of the user who made the entry, starting with the text, through the local user copy's `NormalizedEmail`), `kind` and `reason` (lookup codes, 422 when unknown), and `includeTotal`. It stays newest first with the sequence cursor.

- The existing `ix_stock_entries_history` index covers tenant, product, warehouse and sequence. One product in one warehouse has few entries, so filtering kind and reason after it needs no new index.
- Entries made by a user Inventory hasn't heard of yet have no email. They don't match a search but do match no search.

## R8. Pull requests

**Decision**, following the owner's choice (b) and "each service in their own PR":

| # | Branch | Content |
|---|---|---|
| 01 | `035-backoffice-data-table/01-spec` | spec, plan, research, data model, contracts, quickstart, tasks |
| 02 | `035-backoffice-data-table/02-identity-staff-total` | Identity `/staff` total, with tests |
| 03 | `035-backoffice-data-table/03-product-lists` | Product `/staff` total, `/currencies` search, paging, total and default, with tests |
| 04 | `035-backoffice-data-table/04-inventory-lists` | Inventory `/staff` total, history search, kind, reason and total, with tests |
| 05 | `035-backoffice-data-table/05-data-table` | `app-data-table`, `KeysetPager`, the `source` input on `app-lookup-select`, unit tests; no page uses them yet |
| 06 | `035-backoffice-data-table/06-pages` | the eight tables and the product form's currency choice move onto them; their copies and copied tests go; e2e and screenshot checks pass |
| 07 | `035-backoffice-data-table/07-findings` | line counts, findings, tasks marked done |

Each service PR changes only that service's folder, so only its CI runs (principle I). PRs 02–04 are independent; 05 needs none of them; 06 needs all of them.

## Findings

Measured after PR 06 (#121).

**Lines (SC-003).** The eight table files have 1,092 lines, down from 2,527 (target: under 1,264). The shared table (`data-table/`: table, pager, source, columns, `listParams`) adds 480.

| Table | Before | After |
|---|---|---|
| `users/users-page.ts` | 414 | 174 |
| `tenants/tenants-page.ts` | 300 | 69 |
| `products/products-page.ts` | 414 | 174 |
| `warehouses/warehouses-page.ts` | 410 | 171 |
| `stock/stock-page.ts` | 413 | 172 |
| `currencies/currencies-page.ts` | 184 | 110 |
| `access/staff-roles-list.ts` | 219 | 92 |
| `stock/stock-history.ts` | 173 | 130 |

**Build.** The initial bundle is 502.81 kB raw (116.67 kB transferred), under the 530 kB warning.

**Tests.** 528 backoffice unit tests and lint pass in the Node image. `./scripts/e2e.ps1` passes all 17 tests with the current screenshots. The one change was the Create product check, which now reads the currency from the search field's value. No file under `src/app` outside `data-table/` keeps `cursors` or `prefetch`. `generation` remains only in `lookups/lookup-select.ts`, which guards its own option search and is not a table.

**Differences from R1–R8:**

- Validation errors on the list routes are 400 `validation-failed`, not 422; only `invalid-cursor` is 422. `contracts/list-routes.md` is corrected.
- The table gained four inputs that the contract did not list:
  - `noneText`: "No X yet." when nothing is filtered, with no Clear filters.
  - `searchMaxLength`.
  - `wideSearch`: the Tenants search box is wider.
  - `searchButtonLabel`: the button's name when it differs from the box's label.
- The inputs are named `noAccessMessage` and `errorMessage`. The filters marker is `appFilters`. Columns always use templates.
- `prepare` loads together with the first page instead of before it (fixed on PR 05, test first).
- `listParams` builds the query for every list client in one place.
- Behaviour now shared by every table:
  - Tenants' "Clear search" became "Clear filters".
  - Access gained rows per page, the total, Clear filters and the no-access state.
  - The stock history dialog pages with Previous and Next instead of Load more.
- The product form's currency field is an `app-lookup-select` whose `source` is the Currencies list: search goes through `/currencies?q=`, and names come from the same route.
- In zoneless unit tests, `fixture.whenStable()` waits on open HTTP requests. The specs instead run change detection and wait one macrotask, and call `TestBed.tick()` before `expectOne`.
- Open question for the owner: Identity's `ConcurrentRefreshSucceedsExactlyOnce` can fail under load. OpenIddict revokes the whole token chain when a redeemed refresh token is reused. PR 02 made it steady by running the tests on one app. Sign-in behaviour is unchanged.

**Manual check (dev stack).** Users, Products, Currencies, Warehouses and Stock behave the same, as do Tenants (signed in as the platform admin) and each Access tab (Identity, Product, Inventory).

- Nothing is sent while typing; the search runs on Enter.
- Rows per page offers 10, 25 and 50, and choosing one sends `size`.
- The range shows the total.
- A search that matches nothing shows the table's message and Clear filters.
- "No X yet." shows when the list is empty and nothing is filtered.
- Create product starts on the default currency (EUR) and offers every currency.

Dev has no stock, so the history dialog was not opened there. The e2e inventory test opens it and checks its rows, and its unit tests cover search and paging.
