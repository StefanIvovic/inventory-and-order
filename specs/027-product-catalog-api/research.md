# Research: Product Catalog API

Checked on 2026-11-30 against the repository: Identity's lookups (`UserTypes`, `IdentityLookups`, `ListLookupValues*`), its tenant paging (023, `ListTenantsHandler`) and its `UniqueViolationMapper`; and Product after 026 (`TenantCreatedHandler`, the local users).

## R1. Currencies are tenant data (owner decision, 2026-11-30)

- **Decision**: a currency per product, from the tenant's own list, with EUR as the default. It replaces "one currency per tenant".
- **Global template `default_currencies`**: a migration creates it in every environment, with EUR (Euro, 2) and USD (United States dollar, 2). It is not a lookup: tenants add their own currencies, so it isn't a fixed list, and the constitution's lookup rule doesn't apply.
- **Per-tenant list `tenant_currencies`**: each row holds the code (`^[A-Z]{3}$`), the name (1–100 characters) and the number of decimals (0–4). The tenant admin adds and removes rows. A currency's decimals never change after it's added, because stored prices depend on them.
- **Codes aren't checked against the official ISO list**: the tenant enters the code, name and decimals.
  - **Rejected alternative**: keeping a full ISO catalog in Product (an earlier draft had 16 codes and the ISO minor units in code). The owner chose tenant-managed lists.
  - **Values in the template**: EUR and USD both have 2 decimals per ISO 4217 ([Wikipedia: ISO 4217](https://en.wikipedia.org/wiki/ISO_4217), unofficial; the official list is SIX's "List One").
- **Settings `tenant_settings`**: one row per tenant (`TenantId`, `DefaultCurrency`). Its foreign key into the tenant's list is restricted on delete.

## R2. Seeding currencies per tenant

- **New tenants**: Product's `TenantCreatedHandler` (026) also ensures the tenant has every row of `default_currencies` and a settings row with the default EUR. It runs in the same transaction as the first-admin grant.
  - **Idempotent**: a row is added only when missing.
  - **Defaults chosen later are kept**: an existing settings row is never overwritten.
  - **On the dev stack**: the demo tenant gets its currencies as soon as Identity seeds it.
- **Tenants Product already knows** (constitution V: this one-off migration backfill writes `TenantId` in SQL; it is schema-level data migration, not application code, and every handler still relies on the stamping interceptor): the migration copies the defaults and the EUR default for every distinct `TenantId` in `local_users`, with `INSERT ... SELECT ... ON CONFLICT DO NOTHING`. It runs once per environment. After the 026 reset, the dev stack has only the demo tenant.
- **Lookup tables in the same migration**: this migration also creates the lookup tables for `product-status` (R8), so it must create those before inserting anything.

## R3. The product table

- **`products`** (`ITenantOwned`):

  | Column | Type |
  |---|---|
  | `Id` | uuid |
  | `TenantId` | text(64) |
  | `Sku` | varchar(64), as entered |
  | `NormalizedSku` | varchar(64), collation `C`, the SKU upper-cased |
  | `Name` | varchar(200) |
  | `NormalizedName` | varchar(200), collation `C` |
  | `Description` | varchar(2000), null allowed |
  | `Currency` | char(3) |
  | `Price` | numeric(19,4), with `check (Price >= 0)` |
  | `StatusId` | → `lookup_values` |
  | `CreatedAt` | timestamp |
  | `UpdatedAt` | timestamp |
- **Keys and indexes**:
  - foreign key (`TenantId`, `Currency`) → `tenant_currencies`, restricted on delete
  - unique `ux_products_tenant_sku` (`TenantId`, `NormalizedSku`)
  - `ix_products_tenant_status_sku` (`TenantId`, `StatusId`, `NormalizedSku`)
  - `ix_products_tenant_name` (`TenantId`, `NormalizedName`)
- **SKU format**: `^[A-Za-z0-9._-]{1,64}$`. It's ASCII, so upper-casing in .NET and in Postgres agrees, and `C` ordering is the natural A–Z.
- **Price**: from 0 to 999,999,999,999,999.9999, with no more decimal places than the product's currency allows, judged on the value without trailing zeros. The handler reads the currency's decimals from `tenant_currencies` while it validates.

## R4. The list, following 023

- **Query**: `ListProducts(Q, Status = active, Size = 25, After, IncludeTotal)`. `Status` is `active`, `archived` or `all`; `Size` is 1–100; `Q` is at most 200 characters.
- **Keyset**: on `NormalizedSku`, which is unique per tenant. The cursor is base64url JSON `{ "sku": … }`; the handler takes `size + 1` rows; a bad cursor is 422 `invalid-cursor`.
- **Search**: `NormalizedSku` or `NormalizedName` starts with `upper(q)`, through `StartsWith` with a parameter, so `%` and `_` are escaped.
- **Items**: `ProductItem(Id, Sku, Name, Price, Currency, Status, Actions(CanEdit, CanArchive, CanRestore))`. The screen-level `CanCreate` needs `products.manage`.
- **Plan test** `ProductListPlanTests`: seeds 100,000 products in one tenant, plus 10,000 in another. For no filter, `status=all`, a SKU prefix and a name prefix, it checks that each page is one command with no sequential scan, and that a deep page costs at most twice the first.

## R5. Duplicates

**SKU**: a pre-check `AnyAsync` answers 409 `product-sku-taken`. A `UniqueViolationMapper`, copied from Identity, maps a violation of `ux_products_tenant_sku` to the same 409 when two creates race. A test sends two concurrent creates.

**Currency code**: the pre-check answers 409 `currency-exists`, and the mapper also covers the primary key `pk_tenant_currencies`.

## R6. Removing a currency

`DELETE /currencies/{code}`:
1. `EnsureAsync(settings.manage)`
2. an unknown code is 404 `currency`
3. the tenant's default is 409 `currency-is-default`
4. a currency any product uses, archived included, is 409 `currency-in-use`
5. otherwise the row is removed

**Race**: the foreign keys from `products` and `tenant_settings` are restricted on delete, so a remove and a create that race end in a foreign-key violation on the same constraint for whichever commits second. The mapper picks the error by the request:
- **a `DELETE /currencies/…` request**: 409 `currency-in-use`;
- **a product create or edit**: 409 `currency-unavailable` ("The currency is no longer in the tenant's list").

No row lock is needed: both cases are enforced by the database.

## R7. Editing, archiving, restoring

- **`PUT /products/{id}`**, body `{ name, description, price, currency, sku? }`:
  - an archived product is 409 `product-archived`;
  - a `sku` that differs from the stored SKU, case-sensitive, is 422 `sku-immutable`;
  - a currency that isn't in the tenant's list is 400;
  - a body that changes nothing is a no-op with no event.
- **Archive and restore**: repeating either is a 204 no-op with no event.
- **Shared rules**: every route needs `products.manage`; another tenant's product is 404 `product`.

## R8. The status lookup

Product adds `BuildingBlocks.Lookups` 0.7.0 for `product-status` (`active`, `archived`, at fixed ids):
- `ApplyLookups()` in the model;
- `LookupSeeder.SeedAsync` in `StartupTasks`, after migrations;
- `UseLookupCaching()`;
- `GET /lookups/{typeCode}/values`, a signed-in route copied from Identity, which answers 401 without a token in the no-roles test.

## R9. Events and `Product.Contracts` 0.1.0

- **Records**: `ProductCreated`, `ProductUpdated`, `ProductArchived` and `ProductRestored`, with the identities `product.product-<event>.v1`.
- **Fields**: `ProductId`, `TenantId`, `Sku`, `Name`, `Description`, `Price`, `Currency` and `Status` (a code).
- **Publishing**: `PublishEvent<T>` for all four, returned as `OutgoingMessages`, so they are sent after commit. A change of currency on edit is a `ProductUpdated`.
- **Package**: `Product.Contracts` references `WolverineFx`, with tests that mirror Identity's contracts tests.
- **Topology**: `product.events` (topic) goes into the topology file.
- **Release**: tag `product-contracts/v0.1.0` after merge, with the owner's approval.
- **Currencies don't publish events**: consumers get the currency on each product.

## R10. Permissions and roles

| Permission | Display name |
|---|---|
| `product.products.view` | View products |
| `product.products.manage` | Manage products |
| `product.settings.manage` | Manage settings (currencies and the default) |

- **Administrator**: every permission.
- **Viewer**: `roles.view` and `products.view`.

## R11. Errors

| Code | Status | When |
|---|---|---|
| `product-sku-taken` | 409 | creating a product with a SKU the tenant already uses |
| `product-archived` | 409 | editing an archived product |
| `sku-immutable` | 422 | an edit that changes the SKU |
| `product` | 404 | the product is unknown or belongs to another tenant |
| `currency-exists` | 409 | adding a currency the tenant already has |
| `currency-in-use` | 409 | removing a currency that a product uses |
| `currency-is-default` | 409 | removing the tenant's default currency |
| `currency` | 404 | removing a currency the tenant doesn't have |
| `currency-unavailable` | 409 | a product create or edit whose currency was removed at the same moment |
| `validation-failed` | 400 | a field fails validation; the answer lists each field |
| `invalid-cursor` | 422 | the list gets a malformed cursor |

## R12. Findings from implementing

- **Restrict, not foreign-key**: with `ON DELETE RESTRICT`, deleting a referenced currency fails with `23001` (`restrict_violation`), not `23503`. A create that races a delete still fails with `23503`. The mapper handles both, and a table test asserts `23001`. Without that, a racing removal would have answered 500.
- **Empty tenant on events**: the tenant is stamped on a product only when the changes are saved, after the handler has built its events. The first event test caught `TenantId` empty in every event. `ProductEvents` now takes the tenant from the handler's context.
- **Price padding**: Postgres returns `numeric(19,4)` values padded (`19.9000`). Responses and events use `TenantCurrency.Trim`, so they carry `19.9`; the decimal-places check uses the same trimming.
- **Event JSON**: Wolverine writes the body with camelCase names (`productId`, `tenantId`, …).
- **Redelivered `TenantCreated`**: it seeds currencies only when the tenant has no settings row yet. A redelivery therefore never brings back a currency the admin removed.
- **Slice layout**: the product slices live in `Features/Products/` (create, list and detail, change) rather than one folder per operation; the currency and settings slices in `Features/Currencies/` and `Features/Settings/`.
- **Plan test timing**: seeding 110,000 rows exceeded Npgsql's 30-second command timeout when the whole suite ran in parallel. The seeding and `VACUUM ANALYZE` commands now allow 5 minutes. The plans themselves pass: an index range scan, with deep pages costing about the same as the first.
- **Dev stack, updated without a reset**: the migration backfill gave the demo tenant EUR (its default) and USD; checked read-only through Playwright. `check-topology.ps1` reports "Topology matches." with `product.events` in it.
- **Results**:
  - Product: 133 tests pass;
  - e2e: 6 specs pass, with "Topology matches." and the cleanup check clean;
  - the analyzer, image-pin, package-pin and codegen checks pass.
  - Identity, the gateway and BuildingBlocks are unchanged since 026 and weren't re-run.