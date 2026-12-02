# Tasks: Storefront Catalog for Signed-in Customers

**Input**: Design documents from `specs/029-storefront-catalog/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/http.md, quickstart.md; 027 `contracts/http.md`

**Tests**: Included. Write each test first and see it fail. Product tests use Testcontainers; storefront unit tests run in the Node image (README "Tests"), never on the host.

**Global rules**:
- No comments.
- Search runs on Enter or the button only.
- The UI holds no lists of its own.
- The dev stack is only read.
- Docs and code go in separate commits.
- Product paths are relative to `src/services/product/`; storefront paths to `src/web/storefront/src/app/`.

---

## Phase 1: User Story 3 - Customers' access and the catalog API (P1) 🎯 blocks US1 and US2

**Goal**: customers read the catalog through their fixed default set; staff with view rights read it too; nobody else does. Placed first because both storefront stories call these routes.

**Independent Test**: spec.md US3, through Product's tests.

- [X] T001 [US3] Tests first, `Product.Tests/CustomerPermissionTests.cs` (research.md R1, R2, R4):
  - a customer token of the tenant, with no local user row yet, has `product.catalog.view` and nothing else;
  - a customer marked disabled in `local_users` has nothing, and after `UserDisabled` the cached set is cleared;
  - a customer gets 403 on every 027 route (products, currencies, settings) and on the roles routes;
  - the viewer and the administrator roles include `product.catalog.view` (update `RolesTests.cs` if it lists role permissions).

  See them fail
- [X] T002 [US3] `Product.Api/Authorization/ProductPermissions.cs` (`CatalogView`, display name "View the catalog"), `ProductRoles.cs` (viewer gains it; the administrator has it through `All`) and `ProductPermissionProvider.cs` (customers: the default set unless disabled locally; staff unchanged). T001 green
- [X] T003 [US3] Tests first, `Product.Tests/CatalogTests.cs`, per contracts/http.md and data-model.md `ListCatalog` and `CatalogItem`/`CatalogDetail`:
  - **List**:
    - only active products, sorted by SKU; archived and other tenants' products are never listed;
    - prefix search on SKU or name, ignoring case;
    - paging with `nextCursor`, and the total only with `includeTotal`;
    - a bad cursor is 422 `invalid-cursor`;
    - data-model.md `ListCatalog.size` outside 1–100 is 400;
    - the JSON has exactly the item fields, with no `actions` and no `status`.
  - **Detail**: an active product with its description, and the price trimmed. Archived, unknown and other-tenant products are 404 `not-found`.
  - **Callers**: a customer, the viewer and the administrator get 200; a staff user with no roles gets 403; a call without a token gets 401.

  See them fail
- [X] T004 [US3] `Product.Api/Features/Catalog/` (research.md R3):
  - `Catalog.cs`: the queries, views and validator;
  - `CatalogHandlers.cs`: `EnsureAsync(CatalogView)`, then validation, then the query, reusing `ProductCursor`, `CatalogProduct.Normalize` and `TenantCurrency.Trim`;
  - `CatalogEndpoints.cs`: `GET /catalog/products` and `GET /catalog/products/{id:guid}`, mapping only.

  Add both routes to `Product.Tests/NoRolesRouteTests.cs` first. Then `./scripts/codegen.ps1 -Service product` and `-Check`. T003 and the whole Product suite green

---

## Phase 2: User Story 1 - Browse and search the catalog (P1) MVP

**Goal**: a signed-in customer pages through and searches the shop's products.

**Independent Test**: spec.md US1.

- [X] T005 [P] [US1] Storefront foundations, specs first:
  - `problems.ts` (+ spec): `problemOf(error)` with status and code, as in the backoffice;
  - `catalog/catalog-api.ts` (+ spec): `list` and `get` under `/api/product/catalog/products`; `q` trimmed and left out when empty; `after` and `includeTotal` only when set; and the data-model.md `CatalogListRequest` fields.
- [X] T006 [US1] Spec first, `catalog/catalog-page.spec.ts` (research.md R5):
  - **States**: signed out (sign-in prompt, no request); loading; loaded; empty, with and without a search; error with Try again.
  - **Paging**: sizes 10/25/50, previous and next, the total on the first page, prefetch in the background, and `invalid-cursor` restarts.
  - **Search**: on Enter and the button only; typing sends nothing.
  - **Rows**: SKU, name, and the price as returned followed by the code (`19.9 EUR`); each row links to `/shop/<tenant>/products/<id>`.

  See it fail
- [X] T007 [US1] `catalog/catalog-page.ts`, with long names truncated visually in the list. Route `products` (lazy) inside the shop children in `app.routes.ts`. Products link in `frame/frame.ts`, with `frame/frame.spec.ts` updated first. T006 green

---

## Phase 3: User Story 2 - See one product (P1)

**Goal**: a signed-in customer opens a product and reads its description.

**Independent Test**: spec.md US2.

- [X] T008 [US2] Spec first, `catalog/product-page.spec.ts` (research.md R5):
  - signed out: the sign-in prompt and no request;
  - loaded: name, SKU, price with its code, the description with line breaks kept, and a link back;
  - without a description: no empty block;
  - 404: "This product isn't available." with a link back;
  - other failures: an error with Try again.

  See it fail
- [X] T009 [US2] `catalog/product-page.ts`. Route `products/:id` (lazy). T008 green

---

## Phase 4: Polish

- [X] T010 [P] e2e `tests/e2e/specs/storefront-catalog.spec.ts`, per research.md R7:
  1. The demo admin creates a product through the API (polling until Product has seeded the tenant).
  2. A new customer registers in the demo shop, opens Products, finds the product by search, and opens its page.
  3. The product is archived through the API, and reopening its page shows "isn't available".
- [X] T011 Checks:
  1. The whole Product suite, then the codegen, analyzer, image-pin and package-pin checks.
  2. The storefront's Vitest suite and lint in the Node image, then the production build. Record the initial bundle before and after.
  3. The backoffice suite, unchanged but run once.
  4. `./scripts/e2e.ps1`: all specs pass, the topology matches, and the cleanup check is clean.
  5. Rebuild the dev stack (`./scripts/dev.ps1 up -Profile infra,apps`, no reset). Through Playwright, read-only, check that a visitor sees the sign-in prompt on `/shop/demo/products`.
  6. Check new files for comments.
- [X] T012 Record findings in research.md. Commit docs first, then code in chunks:
  1. Product permissions;
  2. Product catalog routes and regenerated handlers;
  3. storefront API client and problems;
  4. storefront pages, routes and header;
  5. e2e.

  After the owner confirms, push the branch, open the PR and watch CI.

---

## Dependencies

- US3 (T001–T004) comes first: US1 and US2 call its routes.
- T005 needs only the contract, so it can be written alongside US3.
- US1 (T006–T007) → US2 (T008–T009): the product page is reached from the list, and both share the API client.
- Polish comes last. T010 can be written any time after T009.

## Parallel Examples

- T005 (storefront client) alongside T001–T004 (Product).
- T010 (e2e spec) alongside T011's unit-test runs.

## Implementation Strategy

US3 gives customers access and the routes. US1 is the MVP for customers: they can see and search the catalog. US2 adds the product page. Everything ships in one PR.
