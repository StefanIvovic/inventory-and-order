# Research: Backoffice Products and Currencies Pages

Read on 2026-11-30 from `src/web/backoffice/src/app`: the Tenants page and its create dialog (023), the Users page (019, with `app-lookup-select` as a status filter), `LookupsApi`, `problems.ts`, `ConfirmDialog`, the shell navigation, and the budgets in `angular.json`. Also from 027's HTTP contract.

## R1. A copy of the Tenants page's paging

- **Decision**: `ProductsPage` copies `TenantsPage`'s paging logic:
  - the cursor stack, previous and next;
  - page sizes 10, 25 and 50, default 25;
  - the total on the first page;
  - caching and background prefetch of the next page;
  - a generation counter against stale answers;
  - `invalid-cursor` restarts from the first page;
  - search on Enter or the button only.
- **Why**: 023 R6 chose a copy per page until the shared-pager follow-up.
- **Differences from Tenants**:
  - the request also carries `status`;
  - the cache key includes it;
  - each row has action buttons.
  - the price is shown as the API returns it, followed by the currency code (`19.9 EUR`); the page doesn't pad it to the currency's decimals.

## R2. The status filter and status names

- **Filter**: `app-lookup-select` with `typeCode="product-status"`, `service="/api/product"` and `emptyLabel="All"`, starting at `active`.
  - An empty selection sends `status=all`; otherwise the selected code is sent.
  - This is the same component the Users page uses for staff status. It already has a `service` input.
- **Names in the rows**: the page loads `product-status` once in the background, through `LookupsApi`, and maps each code to its name.
  - `LookupsApi.values` gains an optional `service` argument (default Identity), so this isn't Identity-only.
  - If the list fails, the cell stays empty rather than showing the code (owner rule: the UI holds no lists and never falls back to codes).

## R3. The product dialog

- **Fields**: one `ProductDialog`, with signal forms as in `CreateTenantDialog`, for both create and edit:
  - **SKU**: required, pattern `^[A-Za-z0-9._-]{1,64}$`; read-only when editing.
  - **Name**: required, at most 200 characters.
  - **Description**: optional, at most 2000 characters, in a textarea.
  - **Price**: a number of at least 0.
  - **Currency**: a `mat-select`.
- **Currencies**: the dialog loads them from `GET /api/product/currencies` when it opens and preselects the tenant's default; when editing, it preselects the product's own currency.
- **Edit**: loads `GET /products/{id}` for the description, which the list doesn't carry.
- **Client checks**: only the obvious ones (required, length, pattern, ≥ 0). The API decides the price's decimal places and uniqueness; its errors are shown with the API's message: `errors.<field>` next to the field, and other codes (`product-sku-taken`, `currency-unavailable`, `product-archived`, …) at the top.
- **Result**: the dialog closes with the SKU, and the page shows "Product <SKU> saved." and reloads.

## R4. Row actions

- **Buttons per row**: Edit when `canEdit`, Archive when `canArchive`, and Restore when `canRestore`.
- **Archive**: asks for confirmation through `ConfirmDialog`.
- **Restore**: needs no confirmation.
- **After an action**: the page reloads and announces the result. A 404 (the product is gone) shows the API's message in a snack bar, then the page reloads.

## R5. The Currencies page

- **List**: a small table (code, name, decimals, Default) from `GET /api/product/currencies`, not paged; the tenant's list is small.
- **Actions**:
  - **Add**: an `AddCurrencyDialog` with a code (three upper-case letters, upper-cased as typed), a name and decimals (0–4), shown when `canAdd`.
  - **Make default**: when `canSetDefault`.
  - **Remove**: when `canRemove`, after a confirmation.
- **Errors**: the API's error codes (`currency-exists`, `currency-in-use`, `currency-is-default`) are shown with its messages.

## R6. No access and navigation

- **Who loads**: like Users and Roles, the pages load for any signed-in tenant user. A 403 shows "You don't have access to products." without error styling, and the platform admin gets "This page isn't available to you."
- **Navigation**: the shell's staff entries become Home, Users, Roles, Products and Currencies.
- **Routes**: `products` and `currencies`, both lazily loaded.

## R7. API client

`ProductsApi` and `CurrenciesApi` live under `/api/product`, like `TenantsApi`:
- list
- get
- create
- update
- archive
- restore
- currencies, add, remove
- setDefault

## R8. Tests

- **Unit**: Vitest in the Node image, with the same harness as the Tenants and Users pages (`setUpSession`, `HttpTestingController`). Each page gets a spec covering its states (loading, loaded, empty, no access, error); paging, search on Enter only, and the status filter; the flags hiding actions; and each dialog's success and error mapping. Each API client gets a spec for the URLs and parameters.
- **e2e**: `backoffice-products.spec.ts` in the throwaway project, as the demo admin:
  - open Products, create a product priced in USD, and find it by search;
  - edit its price, archive it, and see it under the archived filter;
  - open Currencies and see EUR as the default.

## R9. Bundle

Both pages are lazily loaded. The initial-bundle budget is a 500 kB warning and 1 MB error. The build shows the size before and after, and the change must stay under the warning.
