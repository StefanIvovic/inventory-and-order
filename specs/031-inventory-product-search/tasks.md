# Tasks: Inventory product search

**Input**: Design documents from `specs/031-inventory-product-search/`

**Prerequisites**: plan.md (pull request table), spec.md, research.md, data-model.md, contracts/http.md, quickstart.md

**Tests**: Included. Write each test first and see it fail. Backoffice unit tests run in the Node image (README "Tests"), never on the host; e2e only through `./scripts/e2e.ps1`.

**Global rules**:
- Each phase below is **one pull request** on its own branch `031-inventory-product-search/NN-step` from `master`. Start a phase only after the previous one is merged.
- A pull request holds one kind of change. Wolverine codegen (`scripts/codegen.ps1 -Service inventory`) goes in its own commit.
- Before opening each pull request: rebuild, run the affected tests, and for Inventory `scripts/codegen.ps1 -Service inventory -Check`; for UI and test pull requests also `./scripts/e2e.ps1`.
- No comments; no attribution; search runs on Enter or the button only; a screen never calls another service's API for data.
- Inventory paths are relative to `src/services/inventory/`; backoffice paths to `src/web/backoffice/src/app/`.

---

## Phase 1 — PR 01 `01-spec` (docs)

- [x] T001 Commit spec.md, plan.md, research.md, data-model.md, contracts/, quickstart.md, checklists/ and tasks.md in `specs/031-inventory-product-search/`, docs only, and open the pull request

---

## Phase 2 — PR 02 `02-product-search` (query) [US2, US3]

**Goal**: `GET /products` in Inventory per contracts/http.md, reading the product copy (research.md R1–R3).

**Independent test**: with `MUG-RED` "Red mug", `MUG-BLUE` "Blue mug" and archived `MUG-OLD`, `GET /products?q=mug` returns the two active ones by SKU.

- [x] T002 [US2] Tests first: `Inventory.Tests/ProductSearchTests.cs`:
  - a prefix of the SKU or of the name, ignoring case; empty `q` lists all active products;
  - archived products are never returned, and a restored one is again;
  - order by SKU, `size` default 10, `nextCursor` paging with no repeats or gaps, null on the last page;
  - another tenant's products never appear;
  - 400 `validation-failed` for size 0 or 101 and for `q` over 200 characters; 422 `invalid-cursor`;
  - Viewer, Operator and Manager may search;
  - [US3] a `ProductUpdated` applied to the copy changes what matches and what is returned; an older version applied after it changes nothing.

  See them fail
- [x] T003 [P] [US2] Tests first: `Inventory.Tests/ProductSearchPlanTests.cs` at 100,000 products, 1 in 10 archived, as `StockListPlanTests`: the SKU and name branches use index ranges with no sequential scan, and a deep page costs at most twice the first page's blocks. See them fail
- [x] T004 [US2] `Inventory.Api/Features/ProductCopies/ProductCopyViews.cs` (`ProductMatch`, `ProductMatchList`) and `ProductCopyCursor.cs` per data-model.md (`ProductCopyCursor.Sku`, as `StockCursor`)
- [x] T005 [US2] `Inventory.Api/Features/ProductCopies/SearchProducts/`: `SearchProducts.cs` with its validator (`Size` 1–100, default 10; `Q` at most `ProductCopy.NameMaxLength`), `SearchProductsHandler.cs` (`EnsureAsync(InventoryPermissions.StockView)` first; data-model.md `ProductCopy.IsActive`, `ProductCopy.NormalizedSku`, `ProductCopy.NormalizedName`; the `UNION` of two keyset branches per research.md R2), `SearchProductsEndpoint.cs` (`[WolverineGet("/products")]`). T002 and T003 green; `NoRolesRouteTests` passes with the new route
- [x] T006 [US2] `codegen` commit

---

## Phase 3 — PR 03 `03-receive-dialog-search` (UI) [US1, US2]

**Goal**: the Receive stock dialog uses Inventory's search only (research.md R4).

**Independent test**: the dialog spec sees `GET /api/inventory/products` and never `/api/product/products`.

- [x] T007 [P] [US1] Tests first: `stock/product-search-api.spec.ts`: `ProductSearchApi.search({ q, size, after })` calls `GET /api/inventory/products` with `q` (trimmed, left out when empty), `size` and `after` (left out when null). See them fail
- [x] T008 [US1] Tests first: `stock/receive-dialog.spec.ts` changes:
  - Enter or the button calls `ProductSearchApi` with `size` 10, and nothing calls `ProductsApi`;
  - **More products** shows only with a `nextCursor`, adds the next page to the product select and keeps the choice;
  - no match says "No active product matches. A product created moments ago can take a few seconds to appear.";
  - a failed search says "Products could not be searched.".

  See them fail
- [x] T009 [US1] `stock/product-search-api.ts` (`ProductSearchApi`, `url = ${inventoryService}/products`, types `ProductMatch` and `ProductMatchList`). T007 green
- [x] T010 [US1] `stock/receive-dialog.ts`: replace `ProductsApi` with `ProductSearchApi`, add More products and the new message. T008 green; all backoffice tests and lint green

---

## Phase 4 — PR 04 `04-operator-receives-e2e` (test) [US1]

**Goal**: prove SC-001 and SC-005 end to end.

- [x] T011 [US1] `tests/e2e/specs/inventory-operator.spec.ts`:
  - as the demo admin: create a product, a warehouse and a staff user, and give the user only Inventory's Operator role;
  - as that user: Product refuses the product list with 403; Stock → **Receive stock** finds the product, receives 3, and the Stock row shows 3;
  - no request from the receive dialog goes to `/api/product/`.

  Run `./scripts/e2e.ps1` and the cleanup check
- [x] T012 Record findings in research.md and mark this feature's tasks complete, in a docs commit

---

## Dependencies

- Phases run in order 1 → 4, each after the previous pull request merges.
- Phase 3 needs the route from phase 2 deployed in the e2e stack. Phase 4 needs both.

## Parallel opportunities

- T002 and T003 are separate test files.
- T007 and T008 are separate spec files.

## Implementation strategy

- **MVP**: phases 1–3. After phase 3, an Operator with no Product role can receive stock (US1).
- **Then**: phase 4 locks it in with an end-to-end test.
