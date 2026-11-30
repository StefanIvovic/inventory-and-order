# Implementation Plan: Product Catalog API

**Branch**: `027-product-catalog-api` | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/027-product-catalog-api/spec.md`

## Summary

Product gets its catalog: each tenant manages its own currencies, every product is priced in one of them, and four integration events go out.

- **Currencies (owner decision, 2026-11-30)**:
  - **Defaults**: a migration creates a global `default_currencies` template in every environment, with EUR and USD.
  - **Per tenant**: each tenant gets its own copy in `tenant_currencies`, with EUR as its default. New tenants get it from the 026 `TenantCreated` handler; tenants Product already knows get it from the migration.
  - **Admin routes**: tenant admins add currencies, remove unused ones, and change the default.
  - **Guards**: foreign keys keep the default and any currency a product uses from being removed.
- **Products**:
  - **Price**: an amount and a currency from the tenant's list.
  - **SKU**: a normalized copy in collation `C`, unique per tenant, as in 023.
  - **List**: keyset paging on the normalized SKU, a status filter, SKU or name prefix search, an optional total, and action flags.
  - **Plan test**: at 100,000 products.
- **Duplicates and races**: a pre-check, plus a mapper that turns unique and foreign-key violations into 409s when two requests race, as Identity does.
- **Status**: `product-status` is a lookup, through the existing `BuildingBlocks.Lookups`.
- **Events**: `Product.Contracts` 0.1.0 has four events with explicit identities, published to `product.events`, which the topology file declares.

No BuildingBlocks changes.
## Technical Context

**Language/Version**: C# 14 / .NET 10

**Primary Dependencies**: BuildingBlocks 0.7.0 (adds `BuildingBlocks.Lookups`), WolverineFx 6.65.1, EF Core with Npgsql

**Storage**: the `product` database gets lookup tables, `default_currencies`, `tenant_currencies`, `tenant_settings` and `products`, in one migration that also seeds EUR and USD; the broker gets `product.events`

**Testing**: xUnit v3 with Testcontainers, for:
- handlers and routes
- the concurrency test: two creates with the same SKU; and removing a currency against a product that uses it
- events, checked on a queue bound to `product.events`
- the plan-cost test
- the no-roles route test
- the contracts tests

**Target Platform**: Linux containers

**Project Type**: web service feature

**Performance Goals**: a page of 25 uses an index, with no sequential scan, and a deep page costs at most twice the first (SC-002)

**Constraints**:
- constitution II (contracts with identities, additive only)
- constitution III (handlers and domain methods)
- constitution IV (outbox, no `SaveChanges`)
- constitution V (tenant filter; another tenant's product is 404)
- constitution VI (explicit checks, flags, the no-roles test)
- Lookups and Seed data (constitution's architecture table)

**Scale/Scope**:
- Product: about 25 new files across 7 feature slices, 1 migration, about 8 test files, and regenerated code
- `Product.Contracts`: 4 records
- the topology file

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable | ✅ | All in `src/services/product/`; no new project references |
| II. Shared code via packages | ✅ | `Product.Contracts` 0.1.0 holds only message records with explicit Wolverine identities, and is tagged after merge |
| III. Handlers hold logic | ✅ | Endpoints map to handlers; `Product` holds the edit, archive and restore rules; the handlers orchestrate |
| IV. Transactions and messaging | ✅ | Events are returned as `OutgoingMessages`, so they are sent after commit; no-ops return none |
| V. Multi-tenancy | ✅ | `TenantCurrency`, `TenantSettings` and `CatalogProduct` are `ITenantOwned`; another tenant's product is 404. The `Catalog` migration's one-off backfill writes `TenantId` in SQL for tenants Product already knows (research.md R2); that is a schema migration, not application code, so it isn't a deviation |
| VI. Authorization | ✅ | `EnsureAsync` first; `canCreate`, `canEdit`, `canArchive` and `canRestore` flags; the no-roles test, with the lookups route checked for 401 |
| VII. Tests isolated | ✅ | Testcontainers and the `e2e-test` project |
| VIII. Docker | ✅ | No new image |
| IX, X | ✅ | No comments, no attribution |
| Lookups and seed data | ✅ | `product-status` is a lookup at fixed ids, seeded on start. Currencies are tenant-managed data, not a fixed list, so the lookup rule doesn't apply; the EUR and USD defaults come from a migration |

**Gate: PASS.** **Post-design re-check**: PASS.

## Project Structure

### Documentation

```text
specs/027-product-catalog-api/
├── plan.md, research.md, data-model.md, quickstart.md
├── contracts/http.md, contracts/events.md
└── tasks.md
```

### Source Code

```text
src/services/product/
├── Directory.Packages.props                         + BuildingBlocks.Lookups 0.7.0, WolverineFx
├── Product.Contracts/                               WolverineFx reference; ProductCreated, ProductUpdated, ProductArchived, ProductRestored
├── Product.Api/
│   ├── Program.cs                                   lookups, PublishEvent ×4, UniqueViolationMapper, UseLookupCaching
│   ├── Authorization/ProductPermissions.cs, ProductRoles.cs    new permissions
│   ├── Catalog/ProductStatuses.cs, ProductLookups.cs, ProductErrors.cs, CurrencyErrors.cs, ProductEvents.cs
│   ├── Persistence/CatalogProduct.cs, DefaultCurrency.cs, TenantCurrency.cs, TenantSettings.cs,
│   │   ProductDbContext.cs, StartupTasks.cs (lookup seeding), UniqueViolationMapper.cs, Migrations/<ts>_Catalog
│   ├── Features/Currencies/ListCurrencies*, AddCurrency*, RemoveCurrency*
│   ├── Features/Settings/GetSettings*, SetDefaultCurrency*
│   ├── Features/LocalUsers/TenantCreatedHandler.cs   also seeds the tenant's currencies and settings
│   ├── Features/ListProducts/ListProducts*, ProductCursor.cs
│   ├── Features/GetProduct/, CreateProduct/, UpdateProduct/, ArchiveProduct/ (archive and restore)
│   ├── Features/Lookups/ListLookupValues*           a copy of Identity's
│   └── Internal/Generated/                          regenerated
└── Product.Tests/
    ├── CurrencyTests.cs, TenantCurrencySeedTests.cs, ProductCreateTests.cs, ProductListTests.cs, ProductEditTests.cs
    ├── ProductEventTests.cs, ProductListPlanTests.cs, LookupTests.cs, ProductTableTests.cs
    ├── ContractsPackageTests.cs (updated), ContractsIdentityTests.cs (new)
    └── RolesTests.cs, NoRolesRouteTests.cs (updated)

deploy/infra/rabbitmq/topology.json                   + product.events
```

**Structure Decision**: vertical slices under `Features/`, as in Identity. The entity is `CatalogProduct` so it doesn't clash with the `Product` namespace root.

## Complexity Tracking

No deviations.
