# Implementation Plan: Storefront Catalog for Signed-in Customers

**Branch**: `029-storefront-catalog` | **Date**: 2026-12-01 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/029-storefront-catalog/spec.md`

## Summary

- **Product**:
  - a new permission, `product.catalog.view`;
  - customers get it as their fixed default set, unless Product knows them as disabled;
  - both staff roles get it, so staff who may view products can read the customer catalog too;
  - two new tenant routes, `GET /catalog/products` and `GET /catalog/products/{id}`, that return active products only and no staff fields;
  - pre-generated handlers regenerated.
- **Storefront**:
  - two lazily loaded pages under `/shop/<tenant>/`: `products` (paged list with explicit search) and `products/<id>` (detail);
  - a Products link in the header;
  - a sign-in prompt for visitors.
- **Gateway, Identity, BuildingBlocks**: unchanged. The storefront session already carries the `product` scope.

## Technical Context

**Language/Version**: C# on .NET 10 (Product); TypeScript with Angular 22, signals and Angular Material (storefront)

**Primary Dependencies**:
- Product: Wolverine HTTP handlers, EF Core, `IPermissionManager`, the existing product table and cursor from 027.
- Storefront: the session service and API interceptor, Angular Material tables, and the backoffice's paging copied.

**Storage**: Product's PostgreSQL; no schema change

**Testing**:
- Product: xUnit v3 with Testcontainers, `NoRolesRouteCheck`, and token helpers for staff and customers.
- Storefront: Vitest in the Node image.
- e2e: Playwright in `e2e-test`.

**Target Platform**: Product's container; browsers through the gateway

**Project Type**: a web service plus a web frontend

**Performance Goals**: the catalog list uses the same index range scan as the staff list (027's plan test); the storefront's initial bundle grows by the route entries only

**Constraints**:
- the owner's rules: signed-in customers only; explicit search; the UI holds no lists;
- constitution VI: explicit `EnsureAsync`, fixed customer permissions in code, no-roles route test;
- constitution III: logic in handlers, routes only map;
- constitution VII: e2e only in `e2e-test`;
- constitution IX: no comments.

**Scale/Scope**:
- Product: one new slice (`Features/Catalog/`), changes to the permission provider, permissions and roles, and regenerated handlers.
- Storefront: about 6 new files under `src/app/catalog/`, with their specs; changes to `app.routes.ts` and `frame.ts`.
- One new e2e spec.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable | ✅ | Product and the storefront each change in their own folder and build alone; no contract between them changes beyond a new HTTP route |
| II. Shared code via packages | ✅ | No BuildingBlocks or contracts change; no new package version |
| III. Handlers hold all logic | ✅ | The catalog queries are Wolverine handlers; the endpoint class only maps |
| IV. Transactions and messaging | ✅ | Read-only queries; no messages. Customer access is invalidated by the existing `UserDisabled` handler's `PermissionAssignmentsChanged` |
| V. Multi-tenancy | ✅ | The global tenant filter applies; another tenant's product is 404 |
| VI. Authorization | ✅ | Customers' default set is fixed in code; the handlers call `EnsureAsync(product.catalog.view)`; the no-roles test covers the new routes as tenant routes; a customer test covers the default set |
| VII. Tests isolated | ✅ | Testcontainers for Product; Node image for the storefront; e2e in `e2e-test`; the dev stack is only read |
| VIII. Docker | ✅ | No new image or version |
| IX, X | ✅ | No comments, no attribution |
| Lookups | ✅ | No new list; the catalog carries no status |

**Gate: PASS.** **Post-design re-check**: PASS.

## Project Structure

### Documentation

```text
specs/029-storefront-catalog/
├── plan.md, research.md, data-model.md, quickstart.md
├── contracts/http.md
└── tasks.md
```

### Source Code

```text
src/services/product/
├── Product.Api/
│   ├── Authorization/
│   │   ├── ProductPermissions.cs           + CatalogView
│   │   ├── ProductRoles.cs                 both roles include it
│   │   └── ProductPermissionProvider.cs    customers: the default set unless disabled
│   ├── Features/Catalog/
│   │   ├── Catalog.cs                      queries, views, validator
│   │   ├── CatalogHandlers.cs              list and get
│   │   └── CatalogEndpoints.cs             GET /catalog/products, /catalog/products/{id:guid}
│   └── Internal/Generated/                 regenerated
└── Product.Tests/
    ├── CatalogTests.cs                     customers, staff, filtering, 404s
    ├── CustomerPermissionTests.cs          default set, disabled, staff routes refused
    └── NoRolesRouteTests.cs                + the two routes

src/web/storefront/src/app/
├── app.routes.ts                           + products, products/:id (lazy)
├── frame/frame.ts (+ spec)                 Products link
├── problems.ts (+ spec)                    status and code of an API error
└── catalog/
    ├── catalog-api.ts (+ spec)
    ├── catalog-page.ts (+ spec)
    └── product-page.ts (+ spec)

tests/e2e/specs/storefront-catalog.spec.ts
```

**Structure Decision**: one Product slice per audience (`Features/Products/` for staff, `Features/Catalog/` for customers), and one storefront folder for the two catalog pages.

## Complexity Tracking

No deviations.
