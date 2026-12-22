# Research: Order

Checked on 2026-12-20 against the repository after 037 and the following sources:
- **Inventory**: `Program.cs`, `Persistence/ProductStock.cs`, `StockLevel.cs`, `Features/Stock` (row lock, idempotency key).
- **Product**: `Features/Stock/OnStockChanged`, the catalog's `OnHand > 0` filter.
- **Contracts**: `Identity.Contracts` 0.2.0 (`UserRegistered` carries user type and email), `Product.Contracts` 0.2.0, `Inventory.Contracts` 0.1.0.
- **Messaging**: `BuildingBlocks.Messaging` 0.8.0 `RoutingExtensions` (`PublishEvent`, `SubscribeToEvent`, `ListenToServiceQueue`).
- **Gateway**: `appsettings.json`, with one `api-<service>` route per service and the session required.
- **Topology and config**: `deploy/infra/rabbitmq/topology.json`; `deploy/dev.env`, where `ORDER_DB_PORT=5404` is already reserved.
- **Constitution and plans**: the constitution v1.10.0, and the 030 plan and research.

Owner decisions of 2026-12-20, quoted in the spec's input, are not repeated here.

## R1. Order mirrors Inventory's layout

- **Decision**: `src/services/order/` copies Inventory's structure:
  - `Order.slnx`;
  - `Order.Api`, with vertical slices in `Features/`;
  - `Order.Tests`;
  - `Dockerfile`, `compose.yaml`, `codegen.env`;
  - `Directory.Packages.props` pinned to BuildingBlocks 0.8.0, `Identity.Contracts` 0.2.0, `Product.Contracts` 0.2.0 and `Inventory.Contracts` 0.2.0 (R6).

  The domain folder is `Ordering/`, as Inventory's is `Stock/`.
- **No `Order.Contracts` yet**: Order publishes nothing in this feature. It only sends Inventory's commands and consumes events. The package arrives with phase 3, when Payment needs Order's events. An empty package now would be released and never used.
- **Rationale**: Inventory and Product proved every piece in 024–031: the codegen guard, the no-roles test, the topology, the dead letters and the lookups. No BuildingBlocks change is needed.

## R2. Reservations in Inventory

- **Decision**: a reservation is per product, across the shop's warehouses, not per warehouse.
  - `product_stock` gains `Reserved` (long, ≥ 0, ≤ `OnHand`).
  - New `reservations` table (`TenantId`, `OrderId`, status from the lookup `reservation-status`: `held`, `released`, plus times).
  - New `reservation_lines` table (`OrderId`, `ProductId`, `Quantity`).
  - Available is `OnHand − Reserved`.
- **Rationale**: the owner's scope has no fulfilment, so no warehouse is chosen yet. Shipping will pick warehouses and issue stock out of the ledger. Reserving per product keeps the existing per-product lock as the single serialization point.
- **Alternatives**: reserve per warehouse (rejected: it needs a warehouse-choosing rule nobody has asked for); ledger entries for reservations (rejected: a reservation doesn't change what is physically on hand, and the ledger's sum must stay equal to on hand).

## R3. Serializing reservations with stock changes

- **Decision**: `ReserveStock` locks the `product_stock` row of every line with `SELECT … FOR UPDATE`, in ascending `ProductId` order so that two orders sharing products cannot deadlock. It then checks every line, and either raises `Reserved` on all of them or on none. `ReleaseReservation` takes the same locks in the same order. Receive and adjust already lock the same row (030 R2), so the three are serialized per product.
- **The adjustment rule (FR-018)**: an adjustment already holds the lock, so it also checks `OnHand + quantity ≥ Reserved` and otherwise refuses with 422 `stock-reserved`, naming the reserved units.
- **Missing rows**: a product with no `product_stock` row has nothing available, so its line is short.

## R4. Messages between Order and Inventory

Commands go straight to the target's queue; replies are events on the sender's exchange (constitution, Messaging).

| Message | Kind | From → to | Identity |
|---|---|---|---|
| `ReserveStock(TenantId, OrderId, Lines[ProductId, Quantity])` | command | Order → `inventory` queue | `inventory.reserve-stock.v1` |
| `ReleaseReservation(TenantId, OrderId)` | command | Order → `inventory` queue | `inventory.release-reservation.v1` |
| `StockReserved(TenantId, OrderId)` | event | `inventory.events` | `inventory.stock-reserved.v1` |
| `StockReservationRejected(TenantId, OrderId, Shortages[ProductId, Requested, Available])` | event | `inventory.events` | `inventory.stock-reservation-rejected.v1` |
| `ProductAvailabilityChanged(TenantId, ProductId, Sku, OnHand, Reserved, Available, Version)` | event | `inventory.events` | `inventory.product-availability-changed.v1` |

- **Ownership**: the commands are Inventory's inputs, so they live in `Inventory.Contracts`, the receiver's package. Order references that package.
- **Sending**: Order routes the commands with Wolverine's `PublishMessage<T>().ToRabbitQueue("inventory")` in its `Program.cs`. A BuildingBlocks helper is not worth a release for one service.
- **Idempotency**:
  - **Reserve**: Inventory keys reservations by (`TenantId`, `OrderId`). A repeat of a held reservation publishes `StockReserved` again and changes nothing. A repeat of a rejected one is evaluated again; this is harmless, because Order applies only the first answer.
  - **Release**: a repeat of a released reservation is acknowledged and ignored.
  - **Release before reserve**: a release that finds no reservation is stored as released, so a late reserve for that order is answered `StockReservationRejected` with no shortages and reserves nothing. Order never sends that sequence today, because only Confirmed orders can be cancelled. The rule makes redelivery order harmless.
- **No `ReservationReleased` reply**: Order sets Cancelled when the Manager cancels, in the same transaction that sends the release through the outbox. Delivery is guaranteed, so no reply is needed.

## R5. Availability for Product and Order

- **Decision**: Inventory publishes `ProductAvailabilityChanged` after every change to a product's on hand or reserved: receive, adjust, reserve and release. It carries `product_stock.Version`, which is now also incremented by reserve and release.
- **Product (FR-021)**: Product consumes `ProductAvailabilityChanged` instead of `StockChanged`.
  - Its `OnHand` column is renamed to `Available`, and the catalog's partial index follows it.
  - `StockVersion` keeps its meaning, because both events carry the same per-product version.
  - The `product` queue's binding to `inventory.stock-changed.v1` is replaced in the same pull request.
- **`StockChanged` keeps being published** (constitution II, additive only), but nobody binds to it once Product switches. It stays in the contracts for the ledger's per-warehouse view and future consumers.
- **Order**: Order keeps `Available` and `StockVersion` on its product copy from the same event (R7).
- **Alternative**: add `ProductAvailable` to `StockChanged` (rejected: reservations have no warehouse or entry, so `StockChanged`'s required fields would be meaningless).

## R6. `Inventory.Contracts` 0.2.0

- **Decision**: one additive release with all five new records of R4. Its pull request holds only the records and the package test, and the tag `inventory-contracts/v0.2.0` follows the merge with the owner's approval, as in 030. Handlers that publish or consume the records come in later pull requests.
- **Rationale**: one package version per feature keeps the services' pins simple.

## R7. Product copy in Order

- **Decision**: a `product_copies` table (`TenantId`, `ProductId`, `Sku`, `Name`, `Price`, `Currency`, `IsActive`, `Version`, `Available`, `StockVersion`).
  - It is upserted from the four Product events with their version rule (030 R4), and from `ProductAvailabilityChanged` with its own version.
  - An availability event for a product Order doesn't know yet creates the row with only the stock fields. The row is not orderable until its product fields arrive.
- **Rationale**: the constitution's "Order keeps product prices" and the own-copy rule (principle I).
- **Orderable** means active, with product fields, and `Available ≥` the requested quantity.

## R8. Cart

- **Decision**:
  - **Tables**: `carts` (`TenantId`, `CustomerId`, `Currency`, `UpdatedAt`; one per customer per shop) and `cart_lines` (`CustomerId`, `ProductId`, `Quantity`).
  - **Routes**:
    - `PUT /cart/lines/{productId}` with `{ quantity }` sets a line, adding it if missing.
    - `POST /cart/lines` with `{ productId, quantity }` adds to a line.
    - `DELETE /cart/lines/{productId}` removes a line.
    - `GET /cart` reads the cart.
  - **Concurrency**: changes lock the customer's cart row (`FOR UPDATE`, created with `INSERT … ON CONFLICT DO NOTHING`), so the currency rule holds when two tabs change the cart at once.
- **Currency**: the cart's currency is set by its first line and cleared when its last line is removed. A different currency is 422 `cart-currency`, naming the cart's currency.
- **Lines are not price snapshots**: `GET /cart` joins the copy for the current name, price and availability. A line whose product is archived or no longer covered is flagged `available: false`, and the cart's `canPlaceOrder` is then false.

## R9. Placing an order

- **Decision**: `POST /orders` with an `Idempotency-Key` header and no body, since the order is the cart.
  - **Transaction**, in one go:
    1. lock the cart;
    2. check that every line is orderable (422 `cart-not-orderable` otherwise, and 422 `cart-empty` for an empty cart);
    3. take the next order number;
    4. insert the order and its lines with copied SKU, name, price and line totals;
    5. delete the cart lines;
    6. send `ReserveStock` through the outbox.
  - **Retries**: the key is stored on the order with a unique index (`TenantId`, `IdempotencyKey`). A repeat answers the first order with 200, and a race ends in the unique violation, which is mapped to the first answer (030 R3).
- **Order numbers**: a table `order_numbers` (`TenantId`, `Next`), used with `INSERT … ON CONFLICT DO UPDATE SET Next = order_numbers.Next + 1 RETURNING`. Numbers start at 1001 and have no gaps except after a rollback.
- **Money**: `numeric(19,4)` like Product's price, so a price in a currency with up to four decimals is kept exactly (owner, 2026-12-21). Screens show the currency's own decimals. Line total is unit price × quantity; the order total is the sum of the lines.

## R10. Order states

- **Lookup `order-status`**: `waiting-for-stock`, `confirmed`, `rejected`, `cancelled`, at fixed ids, seeded on start.
- **Transitions**: placed → `waiting-for-stock`; `StockReserved` → `confirmed`; `StockReservationRejected` → `rejected`, with each line's short quantity stored; a Manager's cancel moves `confirmed` → `cancelled`.
- **Late or repeated replies**: a reply for an order that is no longer `waiting-for-stock` is acknowledged and ignored.
- **Times**: `PlacedAt`, `ConfirmedAt`, `RejectedAt`, `CancelledAt`, plus `CancelledBy`.
- **Phase 3**: Payment adds states and the saga takes over the transitions. The lookup grows additively.

## R11. Permissions and roles

| Permission | Display name | Holders |
|---|---|---|
| `order.roles.view` | View roles | Manager |
| `order.roles.assign` | Assign roles | Manager |
| `order.orders.view` | View orders | Viewer, Manager |
| `order.orders.cancel` | Cancel orders | Manager |
| `order.cart.manage` | Manage own cart | every customer |
| `order.orders.place` | Place orders | every customer |
| `order.my-orders.view` | View own orders | every customer |

- **Roles**: `order.viewer` and `order.manager`. A new shop's first admin gets Manager.
- **Customer permissions**: they come from code (`OrderPermissionProvider.CustomerDefaults`), as in Product, and are refused for a disabled customer.
- **Ownership** is enforced in the handlers: the customer routes filter by the caller's user id.

## R12. Lists

- **Staff**: `GET /orders?q=&status=&size=&after=&includeTotal=` returns the shop's orders newest first.
  - Keyset on (`PlacedAt`, `Id`).
  - The search is the exact order number when the text is digits (a leading `#` is ignored), through the number's unique index; otherwise a prefix of the customer's normalized email. A number prefix was dropped because a short one matches almost every order and can't use an index (owner, 2026-12-22). The email is copied onto the order when it is placed (no join, and it keeps working if the user changes later).
  - The response carries screen and item action flags (`canCancel`).
- **Customer**: `GET /my/orders?size=&after=&includeTotal=` lists the caller's own orders, and `GET /my/orders/{id}` returns one.
- **Staff detail**: `GET /orders/{id}`.
- **Shared behaviour**: paging, the total and the invalid-cursor problem are the same as every other list (035). The plan test checks that a page uses an index range.

## R13. Frontends

- **Storefront** (037 design system):
  - **Product page**: a quantity field and Add to cart for signed-in customers.
  - **Top bar**: a cart button with a badge for the unit count, from `GET /cart`, refreshed after each change.
  - **Cart page**: lines with quantity fields set explicitly (on Enter or an Update button, never while typing), Remove, the total and Place order with an `Idempotency-Key`. Placing leads to the order page.
  - **My orders**: the shared table.
  - **Order page**: the order with its status. While the order waits for stock, the page polls every 2 seconds for up to 30 seconds and then offers Refresh.
  - **New areas**: `cart` and `orders` in `navigation.ts`, with breadcrumbs.
- **Backoffice**:
  - **Orders page**: the shared table, with a status filter from the lookup and the explicit search.
  - **Order page**: Cancel opens a confirmation dialog and is shown only when `canCancel` is true.
  - **Stock page**: Reserved and Available columns.
  - **Menu**: an Orders entry.
  - **Access page**: an Order entry in `access-services.ts`.
- **Gateway**: one `api-order` route like the others. Both BFF sessions reach it, and Order's permissions decide.

## R14. Topology and the dev stack

- **Topology file**: `order.events` is not added, since Order publishes nothing. The file gains:
  - the `order` queue;
  - `order.dead-letters`;
  - the `order` queue's bindings to Identity's three events, Product's four events, and three Inventory events (`product-availability-changed`, `stock-reserved`, `stock-reservation-rejected`);
  - the `inventory` queue's binding of the two command identities;
  - the `product` queue's switch from `stock-changed` to `product-availability-changed`.
- **Commands**: they are sent to the `inventory` queue through the default exchange, as Wolverine does with `ToRabbitQueue`. `scripts/check-topology.ps1` is run to see whether it needs to know that commands have no exchange binding. If it does, the script changes in the messaging pull request.
- **Dev reset**: after the Order product-copy pull request merges, the dev stack is reset once with the owner's approval, so that Order's copies are built from the events. The registered dev customer `look@demo.test` is recreated by hand afterwards if needed.

## R15. Findings from implementing

- **PR 09**: the Access page also calls `GET /staff` and `GET /users/{id}/roles` on every service, so Order's role assignment pull request added them with the assign and remove routes.
- **PR 10**: adding a service to the Access page changed the approved Access roles dialog pictures. The owner approved the new pictures.
- **PR 15**: the availability event leaves through the handlers' existing outgoing messages, so Wolverine's generated code did not change and there was no codegen commit.
- **PR 16**: commands need no binding in the topology file. Wolverine sends `ToRabbitQueue("inventory")` through the default exchange with the queue name as routing key, and every queue is bound to the default exchange by RabbitMQ itself. The `inventory` queue therefore gains no bindings, and `check-topology` needs no change.
