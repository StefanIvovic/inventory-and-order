# Research: Storefront Catalog for Signed-in Customers

Read on 2026-12-01 from Product (`Authorization/`, `Features/Products/ListProducts.cs`, `Features/LocalUsers/`, `Product.Tests/NoRolesRouteTests.cs`), BuildingBlocks (`PermissionManager`, `PermissionCache`, `TestTokens`, `NoRolesRouteCheck`), Identity's `ClientPolicies`, the gateway's session scopes, and the storefront (`shop.ts`, `frame`, `account`, `session`, `api.interceptor`).

## R1. One permission for the customer catalog

- **Decision**: a new permission, `product.catalog.view` ("View the catalog").
  - Customers have it as their fixed default set.
  - Both staff roles get it: the administrator through `ProductPermissions.All`, the viewer explicitly.
  - The catalog handlers call `EnsureAsync(product.catalog.view)`.
- **Why**: the owner's rule is that staff who may view products can read both catalogs and customers only the customer catalog. Giving the permission to every role that holds `product.products.view` gives exactly that, with one explicit check per handler (constitution VI) and no `HasAny` logic.
- **Alternative**: checking "customer, or `product.products.view`" in the handler. Rejected: it puts a user-type rule in the handler instead of in the permission set.

## R2. The customer default set

- **Decision**: `ProductPermissionProvider` gives a customer with a tenant `{ product.catalog.view }`, unless Product's local user table has them as disabled. Staff are unchanged: active local staff, then their roles.
- **Why not require a known local customer**: the `UserRegistered` event can arrive after the customer's first call. An empty set would then be cached for 60 seconds (`PermissionOptions.CacheDuration`), and a new customer would be refused for up to a minute. The token is already Identity's signed statement that this is a customer of this tenant.
- **Disabled customers**: `UserDisabledHandler` already marks the local user disabled, and returns `PermissionAssignmentsChanged`, which clears the cache on every instance. No new handler is needed.

## R3. The catalog routes

- **Decision**: `GET /catalog/products` and `GET /catalog/products/{id:guid}` in a new slice, `Features/Catalog/`. They are tenant routes (the default category), so through the gateway they are `/api/product/catalog/...`.
- **List**: query `q`, `size` (1–100, default 25), `after` and `includeTotal`, with no `status`.
  - It reuses 027's query shape: active products only, ordered by normalized SKU, prefix search on SKU or name, and the same cursor (`ProductCursor`).
  - The cursor is shared, so a refused token answers 422 `invalid-cursor`, as on the staff list.
- **Detail**: an active product of the tenant, or 404 `not-found`. An archived product is also 404, so customers can't tell it exists.
- **Views**: `CatalogItem { id, sku, name, price, currency }`, `CatalogList { items, nextCursor, total? }` and `CatalogDetail` (the item plus `description`). There are no action flags, status or timestamps.

## R4. Route tests

- **No-roles test**: `NoRolesRouteCheck` calls every tenant route as a staff user with no roles and expects 403. The two new routes are tenant routes, so they join the expected list unchanged.
- **Customer test**: `TestTokens.For(userId, tenant, UserType.Customer, audience)` issues a customer token.
  - A customer gets 200 on both catalog routes, and 403 on every staff product, currency, settings and roles route.
  - A disabled customer gets 403.
- **Staff test**: the viewer and the administrator get 200 on the catalog routes.

## R5. The storefront pages

- **Routes**: `products` and `products/:id`, lazily loaded inside the shop matcher's children, so URLs are `/shop/<tenant>/products` and `/shop/<tenant>/products/<id>`.
- **Who sees what**:
  - while the session loads, a progress bar;
  - a visitor sees "Sign in to see the products." with Sign in, as the Account page does, and no request is sent;
  - only `signed-in` loads.
- **List**: a copy of the backoffice paging, as decided for each page until the shared pager follow-up:
  - sizes 10, 25 and 50, default 25;
  - the total on the first page;
  - prefetch of the next page;
  - a generation counter against stale answers;
  - `invalid-cursor` restarts from the first page;
  - search on Enter or the button only.

  The columns are SKU, name and price (`19.9 EUR`). Each row links to its product page.
- **Detail**: name as the heading, SKU, price and the description in a block that keeps line breaks (`white-space: pre-line`), with a link back to the list.
  - A 404 shows "This product isn't available." with a link back.
  - Other failures show an error with Try again.
- **Errors**: the storefront gets a small `problems.ts` (status and code), like the backoffice's. Each SPA keeps its own copy.
- **No loading interceptor**: the storefront has none, so each page shows its own progress bar while it loads.

## R6. Header link

`frame.ts` gains a Products link next to the shop's name, shown to everyone. Visitors land on the sign-in prompt.

## R7. Tests

- **Product**:
  - `CatalogTests`: active only; archived and other tenants' products hidden; search; paging; total; detail; and 404 for archived, unknown and other-tenant products.
  - `CustomerPermissionTests`: the default set, a disabled customer, staff routes refused, and staff allowed.
  - The no-roles test, updated.
- **Storefront**: Vitest in the Node image, with the existing session harness and `HttpTestingController`.
  - The list: signed out, loading, loaded, empty (with and without a search), error with Try again, paging, explicit search and `invalid-cursor`.
  - The detail: loaded, without a description, not available, and error.
  - The API client: URLs and parameters.
- **e2e**, `storefront-catalog.spec.ts` in `e2e-test`:
  1. The demo admin creates a product through the API.
  2. A new customer registers in the demo shop, opens Products, finds the product by search, and opens its page.
  3. The product is archived through the API; reopening its page shows "isn't available".

## R8. Codegen

Product ships pre-generated Wolverine handlers (`TypeLoadMode.Static`). The new handlers are generated with the existing codegen command, and the CI guard checks that they match.

## R9. Findings from implementing

- **The 404 code**: `NotFoundException("product")` answers with the shared code `not-found`; "product" only goes into the message ("The requested product was not found."). The first test run caught it. The contract, this research and the tasks now say `not-found`; 027's contract has the same shorthand.
- **New customers**: a customer with no row in `local_users` reads the catalog (tested), so the first call never waits for `UserRegistered`. A disabled customer is refused, and `UserDisabled` clears the cache on the next request (tested).
- **Codegen left half-done**: `codegen.ps1` deletes `Internal/Generated` before writing it. A run that was cut off left the folder missing; rerunning the script restored it, with only the two registries changed and four new catalog files.
- **Storefront bundle**: the initial bundle went from 417.23 kB to 472.37 kB (+55 kB), still under the 500 kB warning. A build without the two lazy routes is 417.40 kB, and a build without the header link is 472.21 kB, so the growth comes from the first lazy routes: the builder moves the parts that the lazy pages and the main bundle share into the main bundle. The pages themselves are lazy chunks: `catalog-page` 197.59 kB and `product-page` 2.93 kB. Loading them eagerly would cost more.
- **Dev stack, updated without a reset**: a visitor at `/shop/demo/products` sees the Products link and the sign-in prompt; checked read-only through Playwright.
- **Results**:
  - Product: 168 tests pass; the codegen, image-pin and package-pin checks pass;
  - storefront: 88 Vitest tests in 11 files pass in the Node image; lint and the production build pass;
  - backoffice: 290 tests pass, unchanged;
  - e2e: 8 specs pass, with "Topology matches." and the cleanup check clean.
