# Tasks: Order

**Input**: Design documents from `specs/038-order/`

**Prerequisites**: plan.md (pull request table), spec.md, research.md, data-model.md, contracts/http.md, contracts/events.md, quickstart.md

**Tests**: Included. Write each test first and see it fail. .NET tests run in the pinned Linux SDK container (`./scripts/test.ps1 -Suite <name>`). SPA unit tests run in the Node image, never on the host. End-to-end tests run only through `./scripts/e2e.ps1`.

**Global rules**:
- **Branches**: each phase below is **one pull request** on its own branch `038-order/NN-step` from `master` (constitution v1.8.0). Start a phase only after the previous one is merged, unless the plan's order of work says otherwise.
- **One kind of change per pull request**. Generated code goes in its own commit: `migration` (EF migration files) and `codegen` (`scripts/codegen.ps1 -Service <name>`).
- **Before each pull request**:
  - rebuild;
  - run every check CI runs for the affected service or app, and see it pass;
  - run `scripts/codegen.ps1 -Service <name> -Check`;
  - for topology changes, run `scripts/check-topology.ps1`;
  - for anything under `src/web/**` or `tests/e2e/**`, run `./scripts/e2e.ps1`.
- **Conventions**: no comments; no attribution; the UI holds no lists; search runs on Enter or the button only; no screenshot pictures are committed; the dev stack is never reset without the owner's approval.
- **Paths**: Order paths are relative to `src/services/order/`, Inventory paths to `src/services/inventory/`, Product paths to `src/services/product/`. Storefront paths are relative to `src/web/storefront/src/app/`, backoffice paths to `src/web/backoffice/src/app/`.

---

## Phase 1 — PR 01 `01-spec` (docs)

- [x] T001 Commit spec.md, plan.md, research.md, data-model.md, contracts/, quickstart.md, checklists/ and tasks.md in `specs/038-order/`, docs only, and open the pull request

## Phase 2 — PR 02 `02-service-project` (setup)

**Goal**: an Order service that starts, answers health and validates tokens (R1).

- [x] T002 Tests first: copy Inventory's `Order.Tests/OrderAppFixture.cs` and `ContainersFixture.cs`, and adapt `HealthTests.cs` and `AuthenticationTests.cs`. See them fail
- [x] T003 Create:
  - `Order.slnx`, `Directory.Build.props`, `Directory.Packages.props` (as Inventory's, without the Product and Inventory contracts for now), `nuget.config`, `codegen.env`;
  - `Order.Api/Order.Api.csproj`, `Order.Tests/Order.Tests.csproj`.
- [x] T004 Create `Order.Api/Program.cs` (as Inventory's, with no subscriptions or publishing), `Health/ReadinessCheck.cs`, `Persistence/OrderDbContext.cs`, `DesignTimeDbContextFactory.cs`, `StartupTasks.cs` and `StartupCompletion.cs`. T002 green
- [x] T005 `migration` commit: `Persistence/Migrations/<ts>_Initial`
- [x] T006 `codegen` commit: `Order.Api/Internal/Generated/`
- [x] T007 Add the Order projects to the root `InventoryAndOrder.slnx`

## Phase 3 — PR 03 `03-container` (deploy)

- [x] T008 `Dockerfile` and `.dockerignore`, as Inventory's
- [x] T009 `compose.yaml` with `order-api` and `order-db` on `ORDER_DB_PORT`; the `deploy/compose.yaml` include; `ORDER_DB_USER` and `ORDER_DB_PASSWORD` in `deploy/dev.env`
- [x] T010 `tests/e2e/compose.e2e.yaml` with `order-db` on tmpfs. Add `order.dead-letters` to `deploy/infra/rabbitmq/topology.json`. Check the image-pin check, `scripts/check-topology.ps1`, and that `./scripts/dev.ps1 up -Profile infra,apps` starts the service healthy

## Phase 4 — PR 04 `04-ci` (ci)

- [x] T011 `.github/workflows/order.yml`, as `inventory.yml`: pack, build, test, codegen guard, smoke start in Static mode
- [x] T012 Add `src/services/order/**` to the paths of `deploy.yml` and `e2e.yml`, and add the suite `Order` to `scripts/test.ps1`

## Phase 5 — PR 05 `05-gateway-route` (gateway)

- [x] T013 Tests first in `src/gateway/Gateway.Tests`: the route table has `api-order` with a session required, and requests are forwarded with the prefix removed. See them fail
- [x] T014 Add the `api-order` route and the `order` cluster to `src/gateway/Gateway.Api/appsettings.json`. T013 green

## Phase 6 — PR 06 `06-user-tables` (database)

- [x] T015 Table tests first: users keyed by tenant and user, with the user type and email stored
- [x] T016 `Persistence/LocalUser.cs` and `RoleAssignment.cs`, in the context
- [x] T017 `migration` commit: `<ts>_LocalUsers`

## Phase 7 — PR 07 `07-roles-route` (route)

- [x] T018 Tests first:
  - `GET /roles` for a Manager, and refused for a Viewer;
  - customers get the customer permissions (R11), a disabled customer gets none, and the platform admin gets none;
  - the no-roles route test covers every route, with the lookups route excluded and 401 for it.
- [x] T019 `Authorization/OrderPermissions.cs`, `OrderRoles.cs` and `OrderPermissionProvider.cs` (with `CustomerDefaults`), and `Features/Roles/ListRoles`
- [x] T020 `codegen` commit

## Phase 8 — PR 08 `08-identity-events` (messaging)

- [x] T021 Tests first:
  - `TenantCreated` gives the admin Manager;
  - `UserRegistered` stores staff and customers with email;
  - `UserDisabled` marks the user;
  - repeats are no-ops, and a tenant mismatch is refused.
- [x] T022 `Features/LocalUsers` handlers. Subscribe to the three events in `Program.cs` and listen to the `order` queue
- [x] T023 Topology: the `order` queue with its dead-letter argument, and the three Identity bindings. Run `scripts/check-topology.ps1`
- [x] T024 `codegen` commit

## Phase 9 — PR 09 `09-role-assignment` (command)

- [x] T025 Tests first, as Inventory's role assignment tests:
  - assign and remove, both idempotent;
  - an unknown role is 400;
  - a customer, or a user of another tenant, is 404;
  - a disabled user is 409;
  - removing one's own Manager role is 409;
  - permission invalidation is published after commit.
- [x] T026 `Features/Roles/AssignRole`, `RemoveRole`
- [x] T027 `codegen` commit

## Phase 10 — PR 10 `10-access-tab` (UI, backoffice)

- [x] T028 Test first in `access/access-services.spec.ts`: the services list has Order at `/api/order`
- [x] T029 Add `{ label: 'Order', url: '/api/order' }` to `access/access-services.ts`. Extend `tests/e2e/specs` access coverage with the Order tab. Run lint, tests and build in the Node image, then `./scripts/e2e.ps1`

## Phase 11 — PR 11 `11-lookup-tables` (database)

- [x] T030 Tests first: `order-status` is seeded with four values at fixed ids, seeding is repeatable, and startup fails on a missing value
- [x] T031 `Ordering/OrderLookups.cs`, and seeding in `StartupTasks`
- [x] T032 `migration` commit: `<ts>_Lookups`

## Phase 12 — PR 12 `12-lookups-route` (route)

- [x] T033 Tests first: `GET /lookups/order-status/values` for any signed-in user, 401 without a token, 404 for an unknown type
- [x] T034 `Features/Lookups`, copied from Inventory
- [x] T035 `codegen` commit

## Phase 13 — PR 13 `13-inventory-contracts` (package, Inventory)

- [x] T036 Tests first in Inventory's contracts package test: the five records have the identities in contracts/events.md and their properties
- [x] T037 `Inventory.Contracts`: `ReserveStock`, `ReservationLine`, `ReleaseReservation`, `StockReserved`, `StockReservationRejected`, `ReservationShortage`, `ProductAvailabilityChanged`
- [x] T038 After the merge, and with the owner's approval, tag `inventory-contracts/v0.2.0`. Pin 0.2.0 in Inventory's, Product's and Order's `Directory.Packages.props` in the next pull request that uses the records

## Phase 14 — PR 14 `14-inventory-reservation-tables` (database, Inventory)

- [x] T039 Table tests first:
  - `Reserved` defaults to 0;
  - the check rejects `Reserved > OnHand` and negative values;
  - reservation lines are keyed by order and product;
  - `reservation-status` is seeded.
- [x] T040 `ProductStock.Reserved`, `Reserve`/`Release` and the version increment; `Persistence/Reservation.cs`, `ReservationLine.cs`; `Stock/StockLookups` gains `reservation-status`
- [x] T041 `migration` commit: `<ts>_Reservations`

## Phase 15 — PR 15 `15-inventory-availability-event` (messaging, Inventory)

- [x] T042 Tests first: a receipt and an adjustment publish `ProductAvailabilityChanged` with on hand, reserved, available and the version; an idempotent repeat publishes nothing
- [x] T043 Publish it from `ReceiveStock` and `AdjustStock`, and `PublishEvent<ProductAvailabilityChanged>()` in `Program.cs`. Pin `Inventory.Contracts` 0.2.0 in Inventory's packages. Add the key to `inventory.events` in the topology file if the check needs it
- [x] T044 `codegen` commit

## Phase 16 — PR 16 `16-inventory-reserve` (messaging, Inventory)

- [x] T045 Tests first:
  - all lines covered → held, `Reserved` raised, `StockReserved` and one availability event per product published;
  - one line short → nothing changes, and `StockReservationRejected` lists the shortages;
  - two concurrent reservations for the last units: exactly one succeeds, and `Reserved ≤ OnHand`;
  - two orders sharing products in opposite order don't deadlock;
  - a redelivered reserve republishes `StockReserved` and doesn't reserve twice;
  - a tenant mismatch is refused.
- [x] T046 `Features/Reservations/ReserveStock/ReserveStockHandler.cs`, with locks in ascending `ProductId` order (R3)
- [x] T047 Topology: route the two command identities into the `inventory` queue (R14). Publish the two replies on `inventory.events`
- [x] T048 `codegen` commit

## Phase 17 — PR 17 `17-inventory-release` (messaging, Inventory)

- [x] T049 Tests first:
  - release of a held reservation lowers `Reserved` and publishes availability;
  - a repeat is a no-op;
  - a release before the reserve stores it as released, and a later reserve is rejected with no shortages.
- [x] T050 `Features/Reservations/ReleaseReservation/ReleaseReservationHandler.cs`
- [x] T051 `codegen` commit

## Phase 18 — PR 18 `18-inventory-adjust-reserved` (command, Inventory)

- [x] T052 Test first: with 5 on hand and 3 reserved, −3 is refused with 422 `stock-reserved` and `reserved: 3`, and −2 is accepted
- [x] T053 Add the rule to `ProductStock`/`AdjustStock` and the error to `StockErrors`
- [x] T054 `codegen` commit, if changed

## Phase 19 — PR 19 `19-inventory-stock-reserved` (query, Inventory)

- [x] T055 Test first: `GET /stock` items carry `reserved` and `available` from the product's row. The plan test still shows an index range
- [x] T056 Join `product_stock` in `ListStock`
- [x] T057 `codegen` commit, if changed

## Phase 20 — PR 20 `20-product-available-column` (database, Product)

- [x] T058 Tests first: the catalog shows products with `Available > 0`. The existing in-stock tests are renamed accordingly
- [x] T059 Rename `OnHand` to `Available` on the entity, the handler and the catalog queries, with the partial index renamed
- [x] T060 `migration` commit: `<ts>_Available`

## Phase 21 — PR 21 `21-product-availability-event` (messaging, Product)

- [x] T061 Tests first: `ProductAvailabilityChanged` sets `Available` when its version is newer and ignores older ones; a fully reserved product leaves the catalog
- [x] T062 Add `Features/Stock/OnAvailabilityChanged`, and remove the `StockChanged` subscription and handler. Pin `Inventory.Contracts` 0.2.0. In the topology file, the `product` queue binds `inventory.product-availability-changed.v1` instead of `inventory.stock-changed.v1`
- [x] T063 `codegen` commit. Run `./scripts/e2e.ps1`, because the storefront's in-stock flow depends on it

## Phase 22 — PR 22 `22-product-copy-table` (database)

- [x] T064 Table tests first: the product fields are nullable until a product event, and the stock fields default to 0
- [x] T065 `Persistence/ProductCopy.cs`, with `ApplyProduct(…, version)`, `ApplyAvailability(available, version)` and `IsOrderable(quantity)`
- [x] T066 `migration` commit: `<ts>_ProductCopies`

## Phase 23 — PR 23 `23-product-events` (messaging)

- [x] T067 Tests first:
  - the four Product events upsert the copy and apply only newer versions;
  - availability applies only newer versions;
  - availability before the product creates the stock-only row;
  - a tenant mismatch is refused.
- [x] T068 `Features/ProductCopies` handlers and subscriptions; pin `Product.Contracts` 0.2.0 and `Inventory.Contracts` 0.2.0
- [x] T069 Topology: the `order` queue's four Product bindings and the availability binding. In a separate docs commit, add the Order copies to the README's "Data ownership" table
- [x] T070 `codegen` commit. After the merge, ask the owner before resetting the dev stack (R14)

## Phase 24 — PR 24 `24-cart-tables` (database)

- [x] T071 Table tests first: one cart per customer, lines keyed by product, and the quantity check of 1 to 999
- [x] T072 `Persistence/Cart.cs` (`Add`, `Set`, `Remove`, the currency rule) and `CartLine.cs`
- [x] T073 `migration` commit: `<ts>_Carts`

## Phase 25 — PR 25 `25-cart-query` (query)

- [x] T074 Tests first:
  - an empty cart;
  - lines with current names and prices;
  - an archived or uncovered line is `available: false` and `canPlaceOrder` is false;
  - only the caller's cart is returned;
  - staff are refused.
- [x] T075 `Features/Carts/GetCart`
- [x] T076 `codegen` commit

## Phase 26 — PR 26 `26-cart-commands` (command)

- [x] T077 Tests first:
  - add a new line, add to an existing line, set, remove, and remove the last line (currency cleared);
  - another currency is 422 `cart-currency`;
  - above available is 422 `not-enough-stock`;
  - an unknown or archived product is 404;
  - quantities 0, 1000 and fractional are 400;
  - two concurrent adds in different currencies leave one currency.
- [x] T078 `Features/Carts/AddCartLine`, `SetCartLine`, `RemoveCartLine`, and the errors in `Ordering/OrderErrors.cs`
- [x] T079 `codegen` commit

## Phase 27 — PR 27 `27-order-tables` (database)

- [x] T080 Table tests first: the number is unique per tenant, the key is unique per tenant, and the line keys and indexes exist
- [x] T081 `Persistence/CustomerOrder.cs` (`Place`, `Confirm`, `Reject`, `Cancel`), `OrderLine.cs` and `OrderNumber.cs`
- [x] T082 `migration` commit: `<ts>_Orders`

## Phase 28 — PR 28 `28-place-order` (command)

- [x] T083 Tests first:
  - placing creates the order with copied lines, the total, number 1001 and then 1002, `waiting-for-stock`, an emptied cart, and `ReserveStock` sent;
  - an empty cart is 422 `cart-empty`, and an unavailable line is 422 `cart-not-orderable`;
  - the same key twice gives one order and 200 on the repeat;
  - two concurrent placements with the same key give one order;
  - a missing key is 400.
- [x] T084 `Features/Orders/PlaceOrder`, and the command route `PublishMessage<ReserveStock>().ToRabbitQueue("inventory")`
- [x] T085 `codegen` commit

## Phase 29 — PR 29 `29-reservation-replies` (messaging)

- [x] T086 Tests first:
  - `StockReserved` confirms;
  - `StockReservationRejected` rejects and stores `ShortBy` per line;
  - a reply for an order no longer waiting is ignored;
  - a redelivered reply is a no-op;
  - a tenant mismatch is refused.
- [x] T087 `Features/Reservations` handlers and subscriptions; topology bindings for the two replies
- [x] T088 `codegen` commit

## Phase 30 — PR 30 `30-my-orders` (query)

- [x] T089 Tests first:
  - only the caller's orders, newest first;
  - paging, the total, and an invalid cursor is 422;
  - another customer's order is 404;
  - the plan test shows an index range.
- [x] T090 `Features/MyOrders/ListMyOrders`, `GetMyOrder`
- [x] T091 `codegen` commit

## Phase 31 — PR 31 `31-staff-orders` (query)

- [x] T092 Tests first:
  - the list carries the customer's email;
  - the status filter, and a search on the exact number (with or without `#`) or the email prefix;
  - `canCancel` only for a Manager and a confirmed order;
  - another tenant's order is 404;
  - plan tests for the unfiltered, status and search shapes.
- [x] T093 `Features/Orders/ListOrders`, `GetOrder`
- [x] T094 `codegen` commit

## Phase 32 — PR 32 `32-cancel-order` (command)

- [x] T095 Tests first:
  - a confirmed order becomes cancelled with time and user, and `ReleaseReservation` is sent;
  - other states are 422 `order-not-cancellable`;
  - a Viewer is 403;
  - a repeat on a cancelled order is 422.
- [x] T096 `Features/Orders/CancelOrder`, and the command route for `ReleaseReservation`
- [x] T097 `codegen` commit

## Phase 33 — PR 33 `33-storefront-add-to-cart` (UI, storefront)

- [ ] T098 Tests first:
  - `orders/order-api.spec.ts`: cart calls and the place-order key;
  - the product page: the quantity field and Add to cart for customers only; the currency and stock errors are shown from problem details;
  - the frame: the cart button's badge shows the cart's units.
- [ ] T099 `orders/order-api.ts`, `orders/cart.service.ts` (the cart signal), the product page changes, and the cart button in `frame/frame.ts`
- [ ] T100 Run lint, tests and build in the Node image, then `./scripts/e2e.ps1`

## Phase 34 — PR 34 `34-storefront-cart` (UI, storefront)

- [ ] T101 Tests first:
  - lines with name, SKU, price, quantity and total;
  - a quantity is set on Enter or Update only, never while typing;
  - Remove;
  - an unavailable line is marked, and Place order is disabled when `canPlaceOrder` is false;
  - Place order sends one key, reuses it on retry, and navigates to the order;
  - visitors get the sign-in prompt;
  - breadcrumbs show Home › Cart.
- [ ] T102 `cart/cart-page.ts`, the route in `shop.routes.ts`, and the `cart` entry in `navigation.ts`
- [ ] T103 Run lint, tests and build in the Node image, then `./scripts/e2e.ps1`

## Phase 35 — PR 35 `35-storefront-orders` (UI, storefront)

- [ ] T104 Tests first:
  - My orders on the shared table (number, date, status name from the lookup, items, total);
  - the order page shows the lines and total;
  - while waiting, the page polls every 2 seconds for up to 30 seconds, then offers Refresh;
  - a rejected order shows its short lines;
  - visitors get the sign-in prompt.
- [ ] T105 `orders/my-orders-page.ts`, `orders/order-page.ts`, routes, the `orders` entry in `navigation.ts`, and the Account menu link
- [ ] T106 Run lint, tests and build in the Node image, then `./scripts/e2e.ps1`

## Phase 36 — PR 36 `36-backoffice-stock-reserved` (UI, backoffice)

- [ ] T107 Test first: the Stock table shows the Reserved and Available columns
- [ ] T108 Add the columns in `stock/stock-page.ts` and the fields in `stock-api.ts`. Run lint, tests and build in the Node image, then `./scripts/e2e.ps1`

## Phase 37 — PR 37 `37-backoffice-orders` (UI, backoffice)

- [ ] T109 Tests first: the shared table with number, date, customer, status, items and total; the status filter from the lookup; an explicit search; the no-access state; the menu entry
- [ ] T110 `orders/orders-api.ts`, `orders/orders-page.ts`, the route, and the `navigation.ts` entry. Run lint, tests and build in the Node image, then `./scripts/e2e.ps1`

## Phase 38 — PR 38 `38-backoffice-order` (UI, backoffice)

- [ ] T111 Tests first:
  - the order page shows the lines, customer and status;
  - Cancel only when `canCancel`, through a confirmation dialog;
  - after cancelling, the status updates;
  - the breadcrumbs carry the order number.
- [ ] T112 `orders/order-page.ts` and `orders/cancel-order-dialog.ts`. Run lint, tests and build in the Node image, then `./scripts/e2e.ps1`

## Phase 39 — PR 39 `39-order-e2e` (test)

- [ ] T113 `tests/e2e/specs/order.spec.ts`, following quickstart.md: receive stock, add to the cart, place, see Confirmed within 5 seconds (SC-002), see the reserved stock, cancel, and see availability back within 5 seconds (SC-005); a currency refusal; a fully reserved product leaves the catalog. Run `./scripts/e2e.ps1`
- [ ] T114 Add the storefront's Cart, My orders and order page to the layout and contrast checks in `storefront-design.spec.ts`, and Orders to the backoffice's contrast checks. No pictures

## Phase 40 — PR 40 `40-findings` (docs)

- [ ] T115 Record findings in research.md R15. Mark the tasks done. Update the README (addresses, roles, the Order queue and copies)

## Dependencies

- **PR 13** (contracts) must merge and be tagged before PRs 15, 21, 23, 28 and 32 pin `Inventory.Contracts` 0.2.0.
- **PRs 14–19** (Inventory) go before 21 (Product) and 28 (place order), because the replies need reservations.
- **PR 23** comes before the cart (25–26), and the dev reset follows it.
- **The UI pull requests** follow the routes they call: 33 needs 26, 34 needs 28, 35 needs 30, 36 needs 19, 37 needs 31, and 38 needs 32.
