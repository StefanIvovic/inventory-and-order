# Tasks: Shared backoffice data table

**Input**: Design documents from `specs/035-backoffice-data-table/`

**Prerequisites**: plan.md (pull request table), spec.md, research.md, data-model.md, contracts/list-routes.md, contracts/data-table.md, quickstart.md

**Tests**: Included. Write each test first and see it fail. .NET suites run with `./scripts/test.ps1 -Suite <Name>`; backoffice unit tests run in the Node image (README "Tests"), never on the host; e2e only through `./scripts/e2e.ps1`. Rebuild before running tests.

**Global rules**:
- Each phase below is **one pull request** on its own branch `035-backoffice-data-table/NN-step` from `master`. Phases 2–5 are independent; phase 6 starts after 2–5 are merged.
- A pull request holds one kind of change; docs commits come first and separately; regenerated Wolverine code is its own commit in the same pull request.
- No comments; no attribution; options and display names only from the APIs; explicit search; no list returns everything at once.
- Service paths are relative to `src/services/<name>/`; backoffice paths are relative to `src/web/backoffice/`.

---

## Phase 1 — PR 01 `01-spec` (docs)

- [x] T001 Commit spec.md, plan.md, research.md, data-model.md, contracts/, quickstart.md, checklists/ and tasks.md in `specs/035-backoffice-data-table/`, docs only, and open the pull request

---

## Phase 2 — PR 02 `02-identity-staff-total` [US1]

**Goal**: Identity's `/staff` reports a total on request (research.md R5, contracts/list-routes.md "GET /staff").

**Independent test**: `./scripts/test.ps1 -Suite Identity` passes with the new tests.

- [x] T002 [US1] Tests first in `Identity.Tests/Users/StaffRoleListTests.cs`: `includeTotal=true` returns `total` equal to the matching staff count with no filter, with `q`, with `role`, and the same total on a later page; without `includeTotal` the body has no `total` property. See them fail
- [x] T003 [US1] `Identity.Api/Features/Roles/ListStaff/ListStaff.cs` and `ListStaffEndpoint.cs`: `IncludeTotal` (data-model.md Services `ListStaff.IncludeTotal`); `Identity.Api/Features/Roles/StaffRoleViews.cs`: `StaffList.Total` written only when set (data-model.md `StaffList.Total`); `ListStaffHandler.cs`: count the filtered query before the cursor, as `ListUsersHandler` does. See T002 and the whole suite pass
- [x] T004 Regenerate Wolverine code for Identity and commit `Identity.Api/Internal/Generated/` on its own; the codegen check passes

---

## Phase 3 — PR 03 `03-product-lists` [US1] [US2] [US5]

**Goal**: Product's `/staff` reports a total; `/currencies` gets search, paging, total and the default currency (research.md R5, R6, contracts/list-routes.md).

**Independent test**: `./scripts/test.ps1 -Suite Product` passes with the new tests.

- [x] T005 [P] [US1] Tests first in `Product.Tests/StaffListTests.cs`: `includeTotal` total with no filter, with `q` (staff without email excluded), with `role`, unchanged across pages; no `total` without `includeTotal`. See them fail
- [x] T006 [P] [US2] Tests first in `Product.Tests/CurrencyTests.cs`: pages ordered by code with `size` and `after`; `q` matches code or name prefix ignoring case and treats `%` and `_` literally; `includeTotal` total; `defaultCurrency` present whatever the page and search; 422 `invalid-cursor` for a bad `after`; 422 for `size` 0 or 101 and `q` over 100; another tenant's currencies never appear. See them fail
- [x] T007 [US1] `Product.Api/Features/Roles/ListStaff/`: `IncludeTotal` and `StaffList.Total` (data-model.md Services `ListStaff.IncludeTotal`, `StaffList.Total`); the handler counts staff matching `role`, and with `q` only staff whose email starts with it. See T005 pass
- [x] T008 [US2] `Product.Api/Features/Currencies/ListCurrencies/`: `ListCurrencies` with `Q`, `Size`, `After`, `IncludeTotal` and its validator (data-model.md `ListCurrencies.Q`, `ListCurrencies.Size`); `CurrencyList` with `NextCursor`, `Total`, `DefaultCurrency` (data-model.md `CurrencyList.*`); new `Product.Api/Features/Currencies/CurrencyCursor.cs` (last code, `invalid-cursor`); endpoint binds `q`, `size`, `after`, `includeTotal`; handler keeps the action flags and the in-use check for the page's codes only. See T006 and the whole suite pass, including the no-roles route test
- [x] T009 Regenerate Wolverine code for Product and commit `Product.Api/Internal/Generated/` on its own; the codegen check passes

---

## Phase 4 — PR 04 `04-inventory-lists` [US1] [US2] [US5]

**Goal**: Inventory's `/staff` reports a total; stock history gets search, Kind and Reason filters and a total (research.md R5, R7, contracts/list-routes.md).

**Independent test**: `./scripts/test.ps1 -Suite Inventory` passes with the new tests.

- [x] T010 [P] [US1] Tests first in `Inventory.Tests/StaffListTests.cs`, mirroring T005. See them fail
- [x] T011 [P] [US2] Tests first for history entries (beside the existing entry tests in `Inventory.Tests/`): `q` matches the user's email prefix and skips entries with no known user; `kind` and `reason` filter and combine; unknown codes give 422; `includeTotal` total; newest first and cursor paging unchanged; 404 for a product with no stock level unchanged. See them fail
- [x] T012 [US1] `Inventory.Api/Features/Roles/ListStaff/`: same change as T007 (data-model.md `ListStaff.IncludeTotal`, `StaffList.Total`). See T010 pass
- [x] T013 [US2] `Inventory.Api/Features/Stock/ListStockEntries/`: `Q`, `Kind`, `Reason`, `IncludeTotal` with validation against `StockEntryKinds` and `AdjustmentReasons` (data-model.md `ListStockEntries.*`); `StockEntryList.Total` (data-model.md `StockEntryList.Total`); endpoint binds the new parameters; handler filters through the local user's `NormalizedEmail` and the lookup ids. See T011 and the whole suite pass
- [x] T014 Regenerate Wolverine code for Inventory and commit `Inventory.Api/Internal/Generated/` on its own; the codegen check passes

---

## Phase 5 — PR 05 `05-data-table` [US1] [US2] [US3] [US4] [US5]

**Goal**: the shared table and pager exist and are fully tested; no page uses them yet (research.md R2–R4, contracts/data-table.md).

**Independent test**: backoffice unit tests and lint pass in the Node image; production build within budget.

- [x] T015 [P] [US1] Tests first in `src/app/data-table/keyset-pager.spec.ts`: cursor stack on Next and Previous, cache hit on Previous, cache key without `includeTotal`, `includeTotal` only for a new page 1, range text with and without total and with thousands separators, restart and reload clear the cache (data-model.md `KeysetPager.*`, `DataRequest.includeTotal`). See them fail
- [x] T016 [US1] `src/app/data-table/data-source.ts` (`DataRequest`, `DataPage`, `DataSource`) and `src/app/data-table/keyset-pager.ts`. See T015 pass
- [x] T017 [US1] [US2] [US3] Tests first in `src/app/data-table/data-table.spec.ts` with a fake source, one test per acceptance scenario: US1 1–8 (sizes, Next, Previous from cache, background prefetch with `{ background: true }`, size change restarts with total, button states, `invalid-cursor` restarts silently, older response ignored); US2 1–5 (nothing sent while typing, Enter and the button apply trimmed text, `filters` change restarts, empty text and Clear filters restore `defaults` and empty the search); US3 1–4 (loading label, 403 no-access, error with Try again, `prepare` failure and retry). See them fail
- [x] T018 [US4] [US5] Tests first, same file: plain and template cells, actions column last, `restart()` and `reload()`, no search box without `searchLabel`, `appearance="dialog"` without cards, the kept classes and `data-filter` attributes. See them fail
- [x] T019 [US1] [US2] [US3] [US4] [US5] `src/app/data-table/column.ts` (`appColumn`, `appActions`) and `src/app/data-table/data-table.ts`: `rxResource` over the current request, last page held in a `linkedSignal`, `contentChildren` columns, projected `[filters]`, models `filters` and `search`, texts from `noun` with overrides, 033 classes. See T017, T018 and all other unit tests pass; lint clean
- [x] T020 [P] [US2] Tests first in `src/app/lookups/lookup-select.spec.ts`: with a `source`, search and paging go to it and not to the lookups API; without one nothing changes. Then add the `source` input in `src/app/lookups/lookup-select.ts`. See them pass
- [x] T021 Production build within the 530 kB warning; record the size

---

## Phase 6 — PR 06 `06-pages` [US1] [US2] [US3] [US4] [US5]

**Goal**: all eight tables and the product form's currency choice use the shared parts; the copies are gone (spec FR-014–FR-018).

**Independent test**: quickstart.md "Pages PR (06)" steps 1–4.

- [x] T022 [P] [US2] API clients gain the new parameters and fields: `src/app/access/access-api.ts` (`includeTotal`, `total`), `src/app/currencies/currencies-api.ts` (`q`, `size`, `after`, `includeTotal`, `nextCursor`, `total`, `defaultCurrency`), `src/app/stock/stock-api.ts` entries (`q`, `kind`, `reason`, `includeTotal`, `total`), with their spec files first
- [x] T023 [US1] [US2] Users: rewrite `src/app/users/users-page.spec.ts` to cover only its columns, Status and Role filters, texts, `prepare` with roles and statuses, Add and Disable; then move `src/app/users/users-page.ts` onto `app-data-table`. See them pass
- [x] T024 [P] [US1] [US2] Tenants, same way: `src/app/tenants/tenants-page.ts` and its spec ("No tenants match this search.")
- [x] T025 [P] [US1] [US2] [US4] Products, same way: `src/app/products/products-page.ts` and its spec
- [x] T026 [P] [US1] [US2] [US4] Warehouses, same way: `src/app/warehouses/warehouses-page.ts` and its spec
- [x] T027 [P] [US1] [US2] [US4] Stock, same way: `src/app/stock/stock-page.ts` and its spec ("No stock matches these filters.", range noun "rows")
- [x] T028 [P] [US1] [US2] [US4] Currencies: tests first for search, paging and total, then `src/app/currencies/currencies-page.ts` on the table
- [x] T029 [P] [US1] [US2] [US4] Access: tests first for rows per page, range with total, cache, Clear filters, shared search across tabs, reload of the current page after Roles; then `src/app/access/staff-roles-list.ts` on the table
- [x] T030 [P] [US5] Stock history: tests first for search, Kind and Reason filters, paging bar with total, no Load more; then `src/app/stock/stock-history.ts` on the table with `appearance="dialog"`
- [x] T031 [US2] Product form: tests first in `src/app/products/product-dialog.spec.ts` for currency search through `/currencies` and the default from `defaultCurrency`; then `src/app/products/product-dialog.ts` uses `app-lookup-select` with a currency source
- [x] T032 All backoffice unit tests and lint pass in the Node image; no file under `src/app` outside `data-table/` keeps `cursors`, `prefetch` or `generation`
- [x] T033 `./scripts/e2e.ps1` passes with the current screenshots (no `-UpdateSnapshots`); fix selectors in `tests/e2e/specs/` only where a table gained controls
- [x] T034 Manual check on the dev stack per quickstart.md step 4, after rebuilding with `./scripts/dev.ps1 up`

---

## Phase 7 — PR 07 `07-findings` (docs)

- [x] T035 `research.md` "Findings": line counts of the eight files before and after (SC-003), build size, anything that differed from R1–R8; README updated where it describes the lists; mark T001–T035 done

---

## Dependencies

- Phase 1 first. Phases 2, 3, 4 and 5 are independent of each other and can merge in any order. Phase 6 needs 2–5 merged. Phase 7 last.
- Within a phase, tests come before the code they test; codegen commits come last in their service phase.

## Parallel opportunities

- Phases 2, 3, 4 and 5 on separate branches at the same time.
- In phase 3: T005 and T006; in phase 4: T010 and T011; in phase 5: T015 and T020.
- In phase 6: T024–T030 touch different folders and can be done in any order after T022.

## Implementation strategy

- MVP: phases 1 and 5, then Users alone from phase 6 (T023), which proves user stories 1–3 on the busiest page. The rest of phase 6 follows in the same pull request.
- Every pull request leaves the system working: service phases are additive except the first-25 currency default (research.md R6), which changes nothing for shops with fewer than 25 currencies until phase 6 lands.
