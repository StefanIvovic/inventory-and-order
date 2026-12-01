# Tasks: Backoffice Products and Currencies Pages

**Input**: Design documents from `specs/028-backoffice-products/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, quickstart.md; 027 `contracts/http.md`

**Tests**: Included. Write each spec first and see it fail. Unit tests run in the Node image (README "Tests"), never on the host.

**Global rules**:
- No comments.
- Search runs on Enter or the button only.
- The UI holds no lists of its own.
- The dev stack is only read.
- Docs and code go in separate commits.
- Paths are relative to `src/web/backoffice/src/app/`.

---

## Phase 1: Foundational

- [X] T001 `lookups/lookups-api.ts`: `values(typeCode, options = {}, service = identityService)`. Spec first in `lookups-api.spec.ts`: Product's service URL is used when it's given, and existing callers are unchanged
- [X] T002 [P] API clients, per data-model.md and 027 `contracts/http.md`; specs first for URLs, parameters (`status`, `q` trimmed and left out when empty, `after`, `includeTotal`) and bodies:
  - `products/products-api.ts` (+ spec): list, get, create, update, archive, restore
  - `currencies/currencies-api.ts` (+ spec): list, add, remove, setDefault

---

## Phase 2: User Story 1 - Browse and find products (P1) 🎯 MVP

**Independent Test**: spec.md US1.

- [X] T003 [US1] Spec first, `products/products-page.spec.ts`:
  - **States**: loading; loaded; empty, with and without a search; no access on 403; error with Try again; not available for the platform admin
  - **Paging**: sizes, previous and next, total on the first page, prefetch in the background, `invalid-cursor` restarts
  - **Search**: on Enter and the button only; typing sends nothing
  - **Status filter**: starts at active; All sends `status=all`; it restarts from the first page
  - **Status names**: from the background `product-status` lookup; an empty cell when it fails
  - **Price**: the API's number followed by its currency code (`19.9 EUR`), not reformatted

  See it fail
- [X] T004 [US1] `products/products-page.ts`, following research.md R1 and R2. Route `products` (lazy) in `app.routes.ts`. Shell entry Products for tenant staff, with `shell/shell.spec.ts` updated first. T003 green

---

## Phase 3: User Story 2 - Create and edit products (P1)

**Independent Test**: spec.md US2.

- [X] T005 [US2] Spec first, `products/product-dialog.spec.ts`:
  - **Create**: loads the currencies and preselects the default; field checks (SKU pattern, name and description lengths, price ≥ 0)
  - **Save**: success closes the dialog with the SKU; `errors.<field>` from the API shows on the field; `product-sku-taken` and `currency-unavailable` show at the top
  - **Edit**: loads the detail, prefills the fields with the product's currency, and the SKU is read-only

  The page spec adds:
  - the create button only with `canCreate`;
  - edit only with `canEdit`;
  - after saving, it shows "Product <SKU> saved." and reloads.

  See it fail
- [X] T006 [US2] `products/product-dialog.ts` (research.md R3) and the page's create and edit actions. T005 green

---

## Phase 4: User Story 3 - Archive and restore (P2)

**Independent Test**: spec.md US3.

- [X] T007 [US3] Spec first, in the page spec:
  - Archive is offered only with `canArchive`, asks for confirmation (cancel sends nothing), then reloads and announces
  - Restore is offered only with `canRestore`
  - a 404 shows the API's message and reloads

  See it fail, then implement it in `products/products-page.ts` (research.md R4)

---

## Phase 5: User Story 4 - Currencies (P2)

**Independent Test**: spec.md US4.

- [X] T008 [US4] Specs first:
  - **`currencies/currencies-page.spec.ts`**:
    - states (loading, loaded, no access, error, not available)
    - the table with a Default marker
    - add, make default and remove, each only with its flag; remove asks for confirmation
    - refusals (`currency-in-use`, `currency-is-default`) shown with the API's message
  - **`currencies/add-currency-dialog.spec.ts`**:
    - code checks (three letters, upper-cased as typed), name, decimals 0–4
    - `currency-exists` and field errors from the API

  See them fail
- [X] T009 [US4] `currencies/currencies-page.ts` and `currencies/add-currency-dialog.ts` (research.md R5). Route `currencies` (lazy) and shell entry Currencies, with `shell/shell.spec.ts` updated first. T008 green

---

## Phase 6: Polish

- [X] T010 [P] e2e `tests/e2e/specs/backoffice-products.spec.ts`, per research.md R8
- [X] T011 Run the whole backoffice Vitest suite and lint in the Node image, then the production build. Record the initial bundle size before and after; it must stay under the 500 kB warning. Then `./scripts/e2e.ps1`: all specs pass, the topology matches, and the cleanup check is clean. Rebuild the dev stack (`./scripts/dev.ps1 up -Profile infra,apps`, no reset) and check, read-only through Playwright, that the demo admin sees Products and Currencies and that both pages load. Check new files for comments
- [X] T012 Record findings in research.md. Commit docs first, then code in chunks:
  1. API clients and lookups
  2. Products page and dialog
  3. Currencies page
  4. shell and routes
  5. e2e

  After the owner confirms, push the branch, open the PR and watch CI

---

## Dependencies

- T001 and T002 come first.
- US1 (T003–T004) → US2 (T005–T006) → US3 (T007): they're all on the same page.
- US4 (T008–T009) needs only Phase 1, so it can run alongside US1–US3.
- Polish comes last. T010 can be written any time after T004.

## Parallel Examples

- T002's two API clients alongside each other.
- US4 (Currencies) alongside US1–US3 (Products).

## Implementation Strategy

The MVP is US1: staff can see and search the catalog. US2 and US3 make it editable. US4 lets admins manage currencies without the API. Everything ships in one PR.
