# Tasks: Inventory

**Input**: Design documents from `specs/030-inventory/`

**Prerequisites**: plan.md (pull request table), spec.md, research.md, data-model.md, contracts/http.md, contracts/events.md, quickstart.md

**Tests**: Included. Write each test first and see it fail. .NET tests run in the pinned Linux SDK container; backoffice unit tests in the Node image (README "Tests"), never on the host; e2e only through `./scripts/e2e.ps1`.

**Global rules**:
- Each phase below is **one pull request** on its own branch `030-inventory/NN-step` from `master` (constitution v1.8.0). Start a phase only after the previous one is merged, unless the Dependencies section says otherwise.
- A pull request holds one kind of change. Generated code goes in its own commit: `migration` (EF migration files) and `codegen` (`scripts/codegen.ps1 -Service <name>`).
- Before opening each pull request: rebuild, run the affected service's tests, `scripts/codegen.ps1 -Service <name> -Check`, and for topology changes `scripts/check-topology.ps1`.
- No comments; no attribution; the UI holds no lists; search runs on Enter or the button only; the dev stack is never reset without the owner's approval.
- Inventory paths are relative to `src/services/inventory/`; Product paths to `src/services/product/`; backoffice paths to `src/web/backoffice/src/app/`.

---

## Phase 1 — PR 01 `01-spec` (docs)

- [X] T001 Commit spec.md, plan.md, research.md, data-model.md, contracts/, quickstart.md, checklists/ and tasks.md in `specs/030-inventory/`, docs only, and open the pull request

---

## Phase 2 — PR 02 `02-service-project` (setup)

**Goal**: an Inventory service that starts, answers health, and validates tokens. Mirrors Product 024 (research.md R1).

- [X] T002 Tests first: `Inventory.Tests/InventoryAppFixture.cs` and `ContainersFixture.cs` copied from Product's; `HealthTests.cs` and `AuthenticationTests.cs` adapted from Product's. See them fail
- [X] T003 Create `Inventory.slnx`, `Directory.Build.props`, `Directory.Packages.props` (BuildingBlocks 0.7.0, Identity.Contracts 0.2.0, Wolverine 6.65.1, as Product's), `nuget.config`, `codegen.env`, `Inventory.Api/Inventory.Api.csproj`, `Inventory.Tests/Inventory.Tests.csproj`
- [X] T004 `Inventory.Api/Program.cs` (as Product's, without subscriptions or publishing), `Inventory.Api/Health/ReadinessCheck.cs`, `Inventory.Api/Persistence/InventoryDbContext.cs`, `DesignTimeDbContextFactory.cs`, `StartupTasks.cs`, `StartupCompletion.cs`. T002 green
- [X] T005 `migration` commit: `Inventory.Api/Persistence/Migrations/<ts>_Initial` (empty model)
- [X] T006 `codegen` commit: `Inventory.Api/Internal/Generated/`
- [X] T007 Add `src/services/inventory/**` projects to the root `InventoryAndOrder.slnx`

## Phase 3 — PR 03 `03-container` (deploy)

- [X] T008 `Dockerfile` and `.dockerignore` (as Product's, images only through build args from `deploy/versions.env`)
- [X] T009 `compose.yaml` with `inventory-api` and `inventory-db` on `INVENTORY_DB_PORT`; `deploy/compose.yaml` include; `deploy/dev.env` `INVENTORY_DB_USER`/`INVENTORY_DB_PASSWORD`
- [X] T010 `tests/e2e/compose.e2e.yaml`: `inventory-db` on tmpfs; check the image-pin check passes and `./scripts/dev.ps1 up` starts the service healthy; the service creates `inventory.dead-letters` at start, so its exchange, queue and binding are added to `deploy/infra/rabbitmq/topology.json` here (moved from T026)

## Phase 4 — PR 04 `04-ci` (ci)

- [X] T011 `.github/workflows/inventory.yml` copied from `product.yml` (build, tests, codegen guard, Static smoke start, cleanup check)
- [X] T012 `.github/workflows/deploy.yml` and `e2e.yml`: add `src/services/inventory/**` to their paths

## Phase 5 — PR 05 `05-gateway-route` (gateway)

- [X] T013 Tests first in `src/gateway/Gateway.Tests/RoutingTests.cs` and `ApiForwardingTests.cs`: `/api/inventory/**` needs a session and forwards with the prefix removed. See them fail
- [X] T014 `src/gateway/Gateway.Api/appsettings.json` route `api-inventory` and cluster `inventory`; `src/gateway/compose.yaml` address. T013 green

## Phase 6 — PR 06 `06-contracts-project` (package)

- [X] T015 Test first: `Inventory.Tests/ContractsPackageTests.cs` adapted from Product's. See it fail
- [X] T016 `Inventory.Contracts/Inventory.Contracts.csproj`, packable, MinVer prefix `inventory-contracts/v`, referencing WolverineFx; add to `Inventory.slnx`. T015 green

---

## Phase 7 — PR 07 `07-user-tables` (database) [US6]

**Goal**: Inventory can store its users and their roles. data-model.md `local_users`, `role_assignments`.

- [X] T017 [US6] Tests first: `Inventory.Tests/LocalUserTableTests.cs`, `RoleAssignmentTableTests.cs` adapted from Product's (keys, tenant filter). See them fail
- [X] T018 [US6] `Inventory.Api/Persistence/LocalUser.cs`, `RoleAssignment.cs`, mapping in `InventoryDbContext.cs`. T017 green
- [X] T019 [US6] `migration` commit: `<ts>_Users`

## Phase 8 — PR 08 `08-roles-route` (route) [US6]

- [X] T020 [US6] Tests first: `Inventory.Tests/RolesTests.cs` (catalogue with display names, `canAssign`) and `NoRolesRouteTests.cs` adapted from Product's. See them fail
- [X] T021 [US6] `Inventory.Api/Authorization/InventoryPermissions.cs`, `InventoryRoles.cs`, `InventoryPermissionProvider.cs` per research.md R7 (customers and the platform admin get nothing, FR-004)
- [X] T022 [US6] `Inventory.Api/Features/ListRoles/` (`GetRoles.cs`, `GetRolesHandler.cs`, `RolesEndpoint.cs`). T020 green
- [X] T023 [US6] `codegen` commit

## Phase 9 — PR 09 `09-identity-events` (messaging) [US6]

- [X] T024 [US6] Tests first: `Inventory.Tests/LocalUserEventTests.cs`, `FirstAdminTests.cs`, `BrokerDeliveryTests.cs` adapted from Product's (idempotent, order-independent, first admin gets `inventory.manager`, disabled user loses permissions). See them fail
- [X] T025 [US6] `Inventory.Api/Features/LocalUsers/` (`IdentityEventTenant.cs`, `TenantCreatedHandler.cs`, `UserRegisteredHandler.cs`, `UserDisabledHandler.cs`); subscriptions and `ListenToServiceQueue()` in `Program.cs`. T024 green
- [X] T026 [US6] `deploy/infra/rabbitmq/topology.json`: `inventory` queue with dead-letter exchange, bindings for the three Identity keys (contracts/events.md)
- [X] T027 [US6] `codegen` commit

## Phase 10 — PR 10 `10-role-assignment` (command) [US6]

- [X] T028 [US6] Tests first: `Inventory.Tests/RoleAssignmentTests.cs` adapted from Product's (contracts/http.md Roles refusals, permission-change message). See them fail
- [X] T029 [US6] `Inventory.Api/Features/AssignRole/` (`AssignRole.cs`, `RoleAssignmentHandlers.cs`, `RoleAssignmentEndpoints.cs`); `Inventory.Api/Users/TenantUsers.cs`, `UserErrors.cs`; add the routes to `NoRolesRouteTests.cs` if it lists them. T028 green
- [X] T030 [US6] `codegen` commit

---

## Phase 11 — PR 11 `11-lookup-tables` (database)

- [x] T031 Tests first: `Inventory.Tests/LookupTests.cs` seeding part (the three types of research.md R6 at fixed ids, repeat-safe, start refused when a value is missing). See them fail
- [x] T032 Reference `BuildingBlocks.Lookups` 0.7.0; `Inventory.Api/Stock/InventoryLookups.cs`, `WarehouseStatuses.cs`, `StockEntryKinds.cs`, `AdjustmentReasons.cs`; `ApplyLookups()` in `InventoryDbContext.cs`; `LookupSeeder.SeedAsync` in `StartupTasks.cs`; `UseLookupCaching()` in `Program.cs`. T031 green
- [x] T033 `migration` commit: `<ts>_Lookups`

## Phase 12 — PR 12 `12-lookups-route` (route)

- [x] T034 Tests first: route part of `Inventory.Tests/LookupTests.cs` (values per type, 401 without a token in `NoRolesRouteTests.cs`). See them fail
- [x] T035 `Inventory.Api/Features/Lookups/` copied from Product's. T034 green
- [x] T036 `codegen` commit

---

## Phase 13 — PR 13 `13-warehouse-table` (database) [US1]

**Goal**: data-model.md `warehouses`.

- [x] T037 [US1] Tests first: `Inventory.Tests/WarehouseTableTests.cs` (unique `warehouses.NormalizedCode` per tenant, same code in another tenant allowed, status foreign key, tenant filter). See them fail
- [x] T038 [US1] `Inventory.Api/Persistence/Warehouse.cs` with fields per data-model.md `warehouses.Code`, `warehouses.NormalizedCode`, `warehouses.Name`, `warehouses.NormalizedName`, `warehouses.Address`, `warehouses.StatusId`; mapping and indexes in `InventoryDbContext.cs`. T037 green
- [x] T039 [US1] `migration` commit: `<ts>_Warehouses`

## Phase 14 — PR 14 `14-create-warehouse` (command) [US1]

- [x] T040 [US1] Tests first: `Inventory.Tests/WarehouseCreateTests.cs` (201 with the item; validation per data-model.md `warehouses.Code`, `warehouses.Name`, `warehouses.Address`; 409 `warehouse-code-taken` ignoring case; two concurrent creates give one 201 and one 409; Viewer and Operator 403). See them fail
- [x] T041 [US1] `Inventory.Api/Stock/WarehouseErrors.cs`; `Inventory.Api/Persistence/UniqueViolationMapper.cs` copied from Product's for `ux_warehouses_tenant_code`; `Inventory.Api/Features/Warehouses/CreateWarehouse.cs`, `WarehouseFieldRules.cs`, `WarehouseViews.cs`. T040 green
- [x] T042 [US1] `codegen` commit
- [x] T042a Constitution 1.9.0 (principle III, `Features/<Area>/<UseCase>/`): restructure the slices of Identity, Product and Inventory into area and use-case folders, one file each for the command with its validator, the handler and the endpoint; shared area types (field rules, views, cursors) in the area folder. No behaviour change; all three test suites green; `codegen` for all three

## Phase 15 — PR 15 `15-change-warehouse` (command) [US1]

- [x] T043 [US1] Tests first: `Inventory.Tests/WarehouseEditTests.cs` (name and address change; different code 422 `code-immutable`; unknown or other tenant 404 `warehouse`). See them fail
- [x] T044 [US1] `Warehouse.Change` domain method in `Inventory.Api/Persistence/Warehouse.cs`; `Inventory.Api/Features/Warehouses/ChangeWarehouse/`. T043 green
- [x] T045 [US1] `codegen` commit

## Phase 16 — PR 16 `16-list-warehouses` (query) [US1]

- [x] T046 [US1] Tests first: `Inventory.Tests/WarehouseListTests.cs` (research.md R8 warehouses: keyset, `q`, `status`, total, `invalid-cursor`, action flags per role) and `WarehouseListPlanTests.cs` (as `ProductListPlanTests.cs`). See them fail
- [x] T047 [US1] `Inventory.Api/Features/Warehouses/ListWarehouses/`, `GetWarehouse/` (`GET /warehouses/{id}`), `WarehouseCursor.cs` in the area. T046 green
- [x] T048 [US1] `codegen` commit

---

## Phase 17 — PR 17 `17-product-version-column` (database, Product) [US2]

**Goal**: research.md R4. data-model.md Product `products.Version`.

- [x] T049 [US2] Tests first: `Product.Tests/ProductTableTests.cs` and `ProductEditTests.cs` (create sets version 1; each edit, archive and restore that changes something adds 1; no-ops don't). See them fail
- [x] T050 [US2] data-model.md Product `products.Version` on `src/services/product/Product.Api/Persistence/CatalogProduct.cs`, incremented by its change methods; mapping in `ProductDbContext.cs`. T049 green
- [x] T051 [US2] `migration` commit in Product: `<ts>_ProductVersion`

## Phase 18 — PR 18 `18-product-event-version` (package, Product) [US2]

- [x] T052 [US2] Tests first: `Product.Tests/ProductEventTests.cs` (each event carries the product's version) and `ContractsPackageTests.cs` (the field exists, identities unchanged). See them fail
- [x] T053 [US2] Add `long Version` to `Product.Contracts/ProductCreated.cs`, `ProductUpdated.cs`, `ProductArchived.cs`, `ProductRestored.cs` (contracts/events.md); set it in `Product.Api/Catalog/ProductEvents.cs`. T052 green
- [x] T054 [US2] `codegen` commit in Product if it changed
- [x] T055 [US2] After merge, with the owner's approval: tag `product-contracts/v0.2.0` on the merge commit and push it

## Phase 19 — PR 19 `19-product-copy-table` (database) [US2]

- [x] T056 [US2] Tests first: `Inventory.Tests/ProductCopyTableTests.cs` (key per data-model.md `product_copies.TenantId`, `product_copies.ProductId`; unique `product_copies.NormalizedSku` per tenant). See them fail
- [x] T057 [US2] `Inventory.Api/Persistence/ProductCopy.cs` with data-model.md `product_copies.TenantId`, `product_copies.ProductId`, `product_copies.Sku`, `product_copies.NormalizedSku`, `product_copies.Name`, `product_copies.NormalizedName`, `product_copies.IsActive`, `product_copies.Version`, and `Apply(version, …)` that ignores versions not greater than `product_copies.Version`; mapping. T056 green
- [x] T058 [US2] `migration` commit: `<ts>_ProductCopies`

## Phase 20 — PR 20 `20-product-events` (messaging) [US2]

- [x] T059 [US2] Tests first: `Inventory.Tests/ProductCopyEventTests.cs` (each of the four events upserts the copy; redelivery is a no-op; an older version after a newer one is ignored; archived sets `IsActive` false; delivery through the broker). See them fail
- [x] T060 [US2] Pin `Product.Contracts` 0.2.0 in `Directory.Packages.props` (`scripts/restore-feed.ps1 -Service inventory`); `Inventory.Api/Features/ProductCopies/On<Event>/`, one folder per Product event; subscriptions in `Program.cs`. T059 green
- [x] T061 [US2] `deploy/infra/rabbitmq/topology.json`: bindings from `product.events` to `inventory` for the four keys
- [x] T062 [US2] `codegen` commit
- [ ] T063 [US2] After merge: ask the owner to approve the one-off dev reset (research.md R12); run it only with approval

---

## Phase 21 — PR 21 `21-ledger-tables` (database) [US2]

**Goal**: data-model.md `product_stock`, `stock_levels`, `stock_entries`.

- [x] T064 [US2] Tests first: `Inventory.Tests/LedgerTableTests.cs` (checks on data-model.md `product_stock.OnHand`, `stock_levels.OnHand`, `stock_entries.OnHandAfter`; unique `stock_entries.IdempotencyKey` per tenant; foreign keys restricted; `stock_entries.Sequence` increases). See them fail
- [x] T065 [US2] Entities, mappings and indexes:
  - `Inventory.Api/Persistence/ProductStock.cs`: data-model.md `product_stock.TenantId`, `product_stock.ProductId`, `product_stock.OnHand`, `product_stock.Version`;
  - `StockLevel.cs`: `stock_levels.TenantId`, `stock_levels.ProductId`, `stock_levels.WarehouseId`, `stock_levels.NormalizedSku`, `stock_levels.NormalizedWarehouseCode`, `stock_levels.OnHand`, `stock_levels.UpdatedAt`;
  - `StockEntry.cs`: `stock_entries.Id`, `stock_entries.Sequence`, `stock_entries.TenantId`, `stock_entries.ProductId`, `stock_entries.WarehouseId`, `stock_entries.KindId`, `stock_entries.Quantity`, `stock_entries.ReasonId`, `stock_entries.OnHandAfter`, `stock_entries.UserId`, `stock_entries.IdempotencyKey`, `stock_entries.CreatedAt`.

  T064 green
- [x] T066 [US2] `migration` commit: `<ts>_Ledger`

## Phase 22 — PR 22 `22-receive-stock` (command) [US2]

- [x] T067 [US2] Spike test first: `Inventory.Tests/StockConcurrencyTests.cs`, 20 concurrent receipts for one product across two warehouses end with on-hand = sum of entries and product total = sum of levels (research.md R2). See it fail or pass; record the transaction-mode finding in research.md R13
- [x] T068 [US2] Tests first: `Inventory.Tests/ReceiveStockTests.cs` (contracts/http.md receipts: 201; validation; 404 `product` and `warehouse`; 409 `product-archived` and `warehouse-inactive`; missing key 400; same key and body 200 with the same answer; same key, other body 422; two concurrent identical submissions record one entry; Viewer 403). See them fail
- [x] T069 [US2] `StockLevel.Receive` and `ProductStock.Apply` domain methods; `Inventory.Api/Stock/StockErrors.cs`; `Inventory.Api/Features/Stock/ReceiveStock/`; in the area, `StockLock.cs` (`FOR SHARE` on the warehouse row, `FOR UPDATE` on `product_stock`, and the `ON CONFLICT DO NOTHING` inserts, research.md R2), `IdempotencyKey.cs`; mapper case for `ux_stock_entries_tenant_key`. T067 and T068 green
- [x] T070 [US2] `codegen` commit

## Phase 23 — PR 23 `23-adjust-stock` (command) [US2]

- [x] T071 [US2] Tests first: `Inventory.Tests/AdjustStockTests.cs` (positive and negative; reason required and from the lookup; 422 `stock-below-zero` with nothing changed; archived product can go down; an inactive warehouse is refused with 409 `warehouse-inactive`; idempotency as receipts). See them fail
- [x] T072 [US2] `StockLevel.Adjust`; `Inventory.Api/Features/Stock/AdjustStock/`. T071 green
- [x] T073 [US2] `codegen` commit

## Phase 24 — PR 24 `24-deactivate-warehouse` (command) [US1]

- [x] T074 [US1] Tests first: `Inventory.Tests/WarehouseDeactivateTests.cs` (204; repeat no-op; 422 `warehouse-has-stock`; receipts then refused with `warehouse-inactive`; edit of an inactive warehouse 409 `warehouse-inactive`; `canDeactivate` flag). See them fail
- [x] T075 [US1] `Warehouse.Deactivate`; `Inventory.Api/Features/Warehouses/DeactivateWarehouse/`; the handler takes `FOR UPDATE` on the warehouse row, then checks `stock_levels`, so a racing receipt (which holds `FOR SHARE`) either finishes first and blocks deactivation, or waits and then sees `warehouse-inactive` (research.md R2); a test runs both concurrently. T074 green
- [x] T076 [US1] `codegen` commit

## Phase 25a — PR 25a `25a-product-copy-name-index` (database) [US3]

- [x] T076a [US3] Tests first: `Inventory.Tests/ProductCopyTableTests.cs` (index `ix_product_copies_tenant_name` on (`TenantId`, `NormalizedName`)). See it fail
- [x] T076b [US3] The index in `InventoryDbContext.cs` (research.md R13). T076a green
- [x] T076c [US3] `migration` commit: `<ts>_ProductCopyNameIndex`

## Phase 25 — PR 25 `25-stock-list` (query) [US3]

- [ ] T077 [US3] Tests first: `Inventory.Tests/StockListTests.cs` (research.md R8 stock: order, `q` on SKU or name, `warehouseId`, zero rows listed, total, `canReceive` and `canAdjust` per role) and `StockListPlanTests.cs` at 100,000 rows. See them fail
- [ ] T078 [US3] `Inventory.Api/Features/Stock/ListStock/` with its `StockCursor.cs`. T077 green
- [ ] T079 [US3] `codegen` commit

## Phase 26 — PR 26 `26-stock-history` (query) [US3]

- [ ] T080 [US3] Tests first: `Inventory.Tests/StockHistoryTests.cs` (newest first; fields per contracts/http.md; the sum of quantities equals on-hand; paging; another tenant 404). See them fail
- [ ] T081 [US3] `Inventory.Api/Features/Stock/ListStockEntries/`. T080 green
- [ ] T082 [US3] `codegen` commit

---

## Phase 27 — PR 27 `27-stock-changed-event` (messaging) [US4]

- [ ] T083 [US4] Tests first: `Inventory.Tests/StockEventTests.cs` (one `StockChanged` per receipt and adjustment, none for repeats, fields per contracts/events.md, `Version` increasing per product) and `ContractsIdentityTests.cs`. See them fail
- [ ] T084 [US4] `Inventory.Contracts/StockChanged.cs`; `Inventory.Api/Stock/StockEvents.cs`; receive and adjust return it as `OutgoingMessages`; `PublishEvent<StockChanged>()` in `Program.cs`. T083 green
- [ ] T085 [US4] `deploy/infra/rabbitmq/topology.json`: `inventory.events` topic exchange
- [ ] T086 [US4] `codegen` commit
- [ ] T087 [US4] After merge, with the owner's approval: tag `inventory-contracts/v0.1.0` and push it

## Phase 28 — PR 28 `28-product-stock-columns` (database, Product) [US4]

- [ ] T088 [US4] Tests first: `Product.Tests/ProductTableTests.cs` (data-model.md Product `products.OnHand`, `products.StockVersion` default 0; the catalog partial index exists). See them fail
- [ ] T089 [US4] data-model.md Product `products.OnHand` and `products.StockVersion` on `CatalogProduct.cs`, with `ApplyStock(onHand, version)` ignoring older versions; mapping and index in `ProductDbContext.cs`. T088 green
- [ ] T090 [US4] `migration` commit in Product: `<ts>_ProductStock`

## Phase 29 — PR 29 `29-product-stock-events` (messaging, Product) [US4]

- [ ] T091 [US4] Tests first: `Product.Tests/StockEventTests.cs` (applies `ProductOnHand`; older version ignored; redelivery no-op; unknown product acknowledged; through the broker). See them fail
- [ ] T092 [US4] Pin `Inventory.Contracts` 0.1.0 in Product's `Directory.Packages.props`; `Product.Api/Features/Stock/OnStockChanged/StockChangedHandler.cs`; subscription in `Program.cs`. T091 green
- [ ] T093 [US4] `deploy/infra/rabbitmq/topology.json`: binding `inventory.stock-changed.v1` from `inventory.events` to `product`
- [ ] T094 [US4] `codegen` commit in Product

## Phase 30 — PR 30 `30-catalog-in-stock` (query, Product) [US4]

- [ ] T095 [US4] Tests first: `Product.Tests/CatalogTests.cs` (products with `OnHand` 0 neither listed nor counted; detail 404; staff list unchanged) and a catalog case in `ProductListPlanTests.cs`. See them fail
- [ ] T096 [US4] `OnHand > 0` in `Product.Api/Features/Catalog/ListCatalog/ListCatalogHandler.cs` and `GetCatalogProduct/GetCatalogProductHandler.cs`. T095 green
- [ ] T097 [US4] `tests/e2e/specs/storefront-catalog.spec.ts`: create a warehouse and receive stock through the API before the customer looks; assert the product appears within 5 s of the receipt and disappears within 5 s of adjusting it to zero (SC-002); run `./scripts/e2e.ps1`
- [ ] T098 [US4] `codegen` commit in Product if it changed

---

## Phase 31 — PR 31 `31-warehouses-page` (UI) [US1]

- [ ] T099 [US1] Tests first: `warehouses/warehouses-api.spec.ts`, `warehouses/warehouses-page.spec.ts` (states: loading, list, empty, no access, error; explicit search; status filter from the lookup; paging 10/25/50) and `shell/shell.spec.ts` (Warehouses entry). See them fail
- [ ] T100 [US1] `warehouses/warehouses-api.ts`, `warehouses/warehouses-page.ts`, route in `app.routes.ts`, entry in `shell/shell.ts`; lookups API for `/api/inventory/lookups`. T099 green

## Phase 32 — PR 32 `32-warehouse-dialogs` (UI) [US1]

- [ ] T101 [US1] Tests first: `warehouses/warehouse-dialog.spec.ts` (create and edit, code read-only on edit, server errors shown) and deactivate confirmation in `warehouses-page.spec.ts`, shown only from action flags. See them fail
- [ ] T102 [US1] `warehouses/warehouse-dialog.ts`, deactivate action in `warehouses-page.ts`. T101 green

## Phase 33 — PR 33 `33-stock-page` (UI) [US3]

- [ ] T103 [US3] Tests first: `stock/stock-api.spec.ts`, `stock/stock-page.spec.ts` (states, explicit search, warehouse filter from the warehouses API, paging) and the Stock entry in `shell/shell.spec.ts`. See them fail
- [ ] T104 [US3] `stock/stock-api.ts`, `stock/stock-page.ts`, route, menu entry. T103 green

## Phase 34 — PR 34 `34-stock-history` (UI) [US3]

- [ ] T105 [US3] Tests first: `stock/stock-history.spec.ts` (entries newest first, kind and reason names from lookups, more pages). See them fail
- [ ] T106 [US3] `stock/stock-history.ts`, opened from a row in `stock-page.ts`. T105 green

## Phase 35 — PR 35 `35-receive-dialog` (UI) [US2]

- [ ] T107 [US2] Tests first: `stock/receive-dialog.spec.ts` (shown only when `canReceive`; product and active warehouse pickers; one `Idempotency-Key` per submission, reused on retry; errors shown). See them fail
- [ ] T108 [US2] `stock/receive-dialog.ts`, `Idempotency-Key` support in `stock/stock-api.ts`. T107 green

## Phase 36 — PR 36 `36-adjust-dialog` (UI) [US2]

- [ ] T109 [US2] Tests first: `stock/adjust-dialog.spec.ts` (shown from `canAdjust`; signed quantity; reason from the lookup; `stock-below-zero` shown). See them fail
- [ ] T110 [US2] `stock/adjust-dialog.ts`. T109 green

## Phase 37 — PR 37 `37-product-first-stock` (UI) [US5]

- [ ] T111 [US5] Tests first: product dialog spec in `products/` (first-stock section only when `canCreate` and `canReceive`; create then receive; 404 `product` retried every 500 ms for up to 5 s; failure message with Retry that reuses the key and never re-creates the product). See them fail
- [ ] T112 [US5] Product dialog in `products/` per research.md R11. T111 green

---

## Phase 38 — PR 38 `38-inventory-e2e` (test)

- [ ] T113 `tests/e2e/specs/inventory.spec.ts` covering quickstart.md "By hand" steps 1–6, with the 5-second storefront assertions of SC-002; run `./scripts/e2e.ps1` and the cleanup check
- [ ] T114 Record findings in research.md R13 and mark this feature's tasks complete, in a docs commit

---

## Dependencies

- Phases run in order 1 → 38, each after the previous pull request merges, except:
  - 31–32 (warehouses UI) may start once 16 is merged;
  - 33–34 (stock UI) once 26 is merged; 35–36 once 23 and 33 are merged;
  - 17–18 (Product) may run alongside 13–16.
- Package tags gate consumers: 20 needs `product-contracts/v0.2.0` (T055); 29 needs `inventory-contracts/v0.1.0` (T087).
- The dev reset (T063) happens once, after 20 merges, with the owner's approval.

## Parallel opportunities

Within a phase, tests and new files in different folders can be written together, for example T037 with T038's entity file, or T099's API spec with its page spec. Across phases, only the exceptions under Dependencies apply, because each phase is one pull request on `master`.

## Implementation strategy

- **MVP**: phases 1–26 give a working Inventory with warehouses, ledger and lists through the API (US1, US2, US3, US6).
- **Then**: 27–30 make the storefront show only stocked products (US4); 31–37 add the backoffice pages (US1, US2, US3, US5); 38 closes with the end-to-end check.
