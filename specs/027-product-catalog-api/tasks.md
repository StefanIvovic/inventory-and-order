# Tasks: Product Catalog API

**Input**: Design documents from `specs/027-product-catalog-api/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/http.md, contracts/events.md, quickstart.md

**Tests**: Included. Write each test first and see it fail.

**Global rules**:
- No comments.
- Run tests after a rebuild.
- Never reset the dev stack.
- Scratch files go to the job scratch folder only.
- Product paths are relative to `src/services/product/`.

---

## Phase 1: Setup

- [ ] T001 Packages:
  - `Directory.Packages.props`: add `BuildingBlocks.Lookups` 0.7.0 and `WolverineFx` 6.65.1
  - `Product.Api.csproj`: reference `BuildingBlocks.Lookups`
  - `Product.Contracts.csproj`: reference `WolverineFx`

  `dotnet build` must pass
- [ ] T002 [P] `deploy/infra/rabbitmq/topology.json`: add `product.events` (topic, durable), per data-model.md "Topology"

---

## Phase 2: Foundational (schema, lookups, permissions)

- [ ] T003 Tests first:
  - **`ProductTableTests.cs`** implements data-model.md `DefaultCurrency.Code`, `.Name` and `.MinorUnits`; `TenantCurrency.TenantId`, `.Code`, `.Name` and `.MinorUnits`; `TenantSettings.DefaultCurrency`; and `CatalogProduct.Sku`, `.NormalizedSku`, `.Name`, `.NormalizedName`, `.Description`, `.Currency`, `.Price` and `.StatusId`. It checks:
    - the EUR and USD default rows exist after migrations
    - `ux_products_tenant_sku` refuses the same normalized SKU in one tenant and allows it in another
    - the price check refuses a negative price
    - the `MinorUnits` check refuses 5
    - the foreign key refuses a product whose currency isn't in its tenant's list
    - removing a currency that a product or the settings use is refused
    - the tenant filter
  - **`LookupTests.cs`**: `product-status` is seeded with `active` and `archived` on start; `GET /lookups/product-status/values` answers signed-in users and is 401 without a token
  - **`RolesTests.cs`**: the administrator lists all five permissions; the viewer lists `products.view` and `roles.view`

  See them fail
- [ ] T004 Implement:
  - `Persistence/DefaultCurrency.cs`, `TenantCurrency.cs`, `TenantSettings.cs` and `CatalogProduct.cs`, with the domain methods from data-model.md
  - `ProductDbContext.cs`: the mappings, collations, checks, keys, indexes and `ApplyLookups()`
  - `Catalog/ProductStatuses.cs` and `ProductLookups.cs`; `StartupTasks.cs` seeds the lookups after migrations
  - the `Catalog` migration: tables, indexes, the EUR and USD inserts, and the per-known-tenant copy and EUR default (research.md R2)
  - `Features/Lookups/ListLookupValues*` copied from Identity; `UseLookupCaching()` in `Program.cs`
  - `Authorization/ProductPermissions.cs` and `ProductRoles.cs`, per research.md R10
  - `Persistence/UniqueViolationMapper.cs` (research.md R5 and R6), registered in `Program.cs`

  T003 must be green

---

## Phase 3: User Story 1 - Manage the tenant's currencies (P1)

**Independent Test**: spec.md US1.

- [ ] T005 [US1] Tests first:
  - **`TenantCurrencySeedTests.cs`**:
    - `TenantCreated` gives the tenant EUR and USD and the default EUR
    - delivering it twice, or after the admin has removed USD or changed the default, changes nothing that already exists
    - the migration seeds tenants that already have local users: apply the migrations to a database that has a `local_users` row inserted before the `Catalog` migration, using the EF migrator to a target
  - **`CurrencyTests.cs`**: every row of contracts/http.md "Currencies and settings":
    - list, add, remove and default, with the flags
    - the errors and their order
    - another tenant's list is never visible

  See them fail
- [ ] T006 [US1] Implement:
  - `TenantCreatedHandler.cs` seeds the currencies and settings, per research.md R2
  - `Features/Currencies/ListCurrencies*`, `AddCurrency*` and `RemoveCurrency*`
  - `Features/Settings/GetSettings*` and `SetDefaultCurrency*`
  - `Catalog/CurrencyErrors.cs`

  T005 must be green

---

## Phase 4: User Story 2 - Create and browse products (P1) 🎯 MVP

**Independent Test**: spec.md US2.

- [ ] T007 [US2] Tests first:
  - **`ProductCreateTests.cs`**:
    - create with and without a currency (the default is used)
    - every validation rule in data-model.md, including decimals per currency (EUR allows 2; a currency added with 0 allows none; `10.50` is allowed for EUR)
    - a currency not in the list is 400
    - a duplicate SKU in another case is 409; the same SKU in another tenant is fine
    - two concurrent creates with the same SKU give one 201 and one 409
    - removing a currency raced against a create that uses it: never both succeed; the losing remove is 409 `currency-in-use`, the losing create is 409 `currency-unavailable`
    - another tenant's id is 404
  - **`ProductListTests.cs`**:
    - SKU order, sizes 10, 25 and 50, the cursor, `invalid-cursor` and the total
    - SKU and name prefix search, ignoring case, with `%` and `_` matched literally
    - the status filter
    - the item and screen flags for an administrator and a viewer
    - the detail view
  - **`ProductListPlanTests.cs`**, per research.md R4

  See them fail
- [ ] T008 [US2] Implement:
  - `Features/CreateProduct/`, `Features/ListProducts/` (with `ProductCursor.cs`) and `Features/GetProduct/`
  - `Catalog/ProductErrors.cs`

  T007 must be green

---

## Phase 5: User Story 3 - Edit, archive and restore (P2)

**Independent Test**: spec.md US3.

- [ ] T009 [US3] Tests first in **`ProductEditTests.cs`**:
  - edit the name, description, price and currency
  - a SKU change is 422; an archived product is 409
  - an unchanged edit is a no-op
  - archive and restore, each idempotent
  - the flags follow the status
  - 404 for another tenant

  See them fail
- [ ] T010 [US3] Implement `Features/UpdateProduct/` and `Features/ArchiveProduct/` (archive and restore). T009 must be green

---

## Phase 6: User Story 4 - Events (P2)

**Independent Test**: spec.md US4.

- [ ] T011 [US4] Tests first:
  - **`ProductEventTests.cs`**:
    - with an own broker (as `BrokerDeliveryTests`), bind a capture queue to `product.events` for the four identities
    - create, edit, archive and restore each produce exactly one event with the full state and the tenant on the envelope
    - a refused or no-op request produces none
  - **`ContractsIdentityTests.cs`** (new) and **`ContractsPackageTests.cs`** (updated), mirroring Identity's

  See them fail
- [ ] T012 [US4] Implement:
  - `Product.Contracts/ProductCreated.cs`, `ProductUpdated.cs`, `ProductArchived.cs` and `ProductRestored.cs`
  - `Catalog/ProductEvents.cs` builds them from a product and its currency
  - the handlers return them in `OutgoingMessages`
  - `PublishEvent` ×4 in `Program.cs`

  T011 must be green

---

## Phase 7: Polish

- [ ] T013 `NoRolesRouteTests.cs` lists every new tenant route; the lookups route is checked for 401. `./scripts/codegen.ps1 -Service product`, then commit `Internal/Generated/` and check `-Check`. The whole Product suite must be green
- [ ] T014 [P] e2e: `tests/e2e/specs/product-catalog.spec.ts`. As the demo admin through the gateway:
  - `GET /api/product/currencies` lists EUR and USD with EUR as the default
  - create a product with a unique SKU, then find it with a search
- [ ] T015 Rebuild, then run Product, Identity and the gateway, plus `check-analyzers`, `RepoChecks images` and `packages`, and `./scripts/e2e.ps1` (with "Topology matches."). Update the dev stack with `./scripts/dev.ps1 up -Profile infra,apps` (no reset), then check `./scripts/check-topology.ps1`. Then, read-only through Playwright, check that the demo admin's `GET /api/product/currencies` lists EUR and USD with EUR as the default. Never create or change data on the dev stack; creating products is covered by e2e. Check new files for comments
- [ ] T016 Record findings in research.md. Commit in chunks:
  1. docs
  2. schema and lookups
  3. currencies
  4. products
  5. events and contracts
  6. topology and e2e

  After the owner confirms, push the branch, open the PR and watch CI. After merge, and with the owner's approval, tag `product-contracts/v0.1.0` on the merge commit

---

## Dependencies

- T001 → T003 → T004 → everything else. T002 can run any time.
- US1 (T005–T006) comes before US2: a product needs a tenant currency.
- US2 (T007–T008) → US3 (T009–T010) → US4 (T011–T012), because the events hook into all the product handlers.
- Polish comes last. T014 can run alongside T013.

## Parallel Examples

- T002 (topology) alongside Phase 2.
- T014 (e2e spec) alongside T013.

## Implementation Strategy

The MVP is currencies plus create and browse: a tenant can price and list products. Edit, archive and restore, and then the events, complete the API for 028 and for later consumers. Everything ships in one PR.
