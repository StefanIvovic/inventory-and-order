# Quickstart: Storefront Catalog for Signed-in Customers

## Product

```pwsh
dotnet test src/services/product/Product.slnx
./scripts/codegen.ps1 -Service product -Check
```

Expected: every test passes, including `CatalogTests`, `CustomerPermissionTests` and the no-roles test with the two catalog routes; the codegen check reports no diff.

## Storefront unit tests (Node image)

As in README "Tests", with the storefront folder in place of the backoffice. Expected: every spec passes, including the catalog pages and API client; lint and the production build pass.

## End to end

```pwsh
./scripts/e2e.ps1
```

Expected: every spec passes, including `storefront-catalog.spec.ts`, with "Topology matches." and a clean cleanup check.

## Dev stack (by hand, for the owner)

```pwsh
./scripts/dev.ps1 up -Profile infra,apps
```

Open http://localhost:8080/shop/demo/products. A visitor sees the sign-in prompt; a registered customer sees the demo shop's active products and can open one. The contract is in [contracts/http.md](contracts/http.md).
