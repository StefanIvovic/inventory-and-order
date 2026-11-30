# Quickstart: Product Catalog API

## Tests

```pwsh
dotnet test --project src/services/product/Product.Tests
```

Expected: every test passes, including:
- **Currencies**: the per-tenant seed from `TenantCreated` and from the migration, adding and removing currencies, the default, and the race with products; the status lookup and its seeding.
- **Products**: create, validation, duplicate SKU (concurrent and in different case), list paging, search and status filter, detail, edit, archive and restore, and the action flags.
- **Events**: one per change and none for no-ops, checked by binding a queue to `product.events`.
- **Plan cost**: the test over 100,000 products.
- **Routes**: the no-roles route test over every new route.

## End to end

```pwsh
./scripts/e2e.ps1
```

Expected: "Topology matches." (with `product.events` in it), all specs pass, and the cleanup check is clean.

## Dev stack (manual)

```pwsh
./scripts/dev.ps1 up -Profile infra,apps
```

For the owner to run by hand; automated checks never write to the dev stack. Signed in as the demo admin (from `deploy/dev.env`), through `/api/product` with `X-Bff-App: backoffice`:
1. `GET /currencies` → EUR and USD, with EUR as the default.
2. `POST /products` → 201.
3. `GET /products?includeTotal=true` → the product is listed, with `total: 1`.
