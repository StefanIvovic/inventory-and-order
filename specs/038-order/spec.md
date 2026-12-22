# Feature Specification: Order

**Feature Branch**: `038-order/01-spec` (one branch per pull request, `038-order/NN-step`)

**Created**: 2026-12-20

**Status**: Draft

**Input**: User description: "Feature 038 order: the Order service. Owner decisions (2026-12-20):
- **Scope**: a customer places an order and Inventory reserves its stock (reservations are new in Inventory). The order waits as pending, and staff can cancel it, which releases the reservation. Payment, the `OrderFulfillmentSaga` with timeouts, and compensation come in phase 3, built on top of this.
- **Cart**: a server cart in Order's database, one per customer, with prices checked against Order's own product copy.
- **Currency**: one currency per order. A cart holds one currency, and adding a product in another currency is refused with a clear message.
- **Staff**: view and cancel only. There is an orders list and detail, and cancelling a pending order releases its reservation. Order roles are given on the Access page. Fulfilment and shipping come later."

## User Scenarios & Testing *(mandatory)*

The users are a shop's customers in the storefront and the shop's staff in the backoffice. Customers can browse products that are in stock (029, 030) but can't buy anything yet. This feature lets them collect products in a cart and place an order. The shop's stock is set aside for the order as soon as it is placed. Staff see every order and can cancel one, which puts its stock back on sale.

### User Story 1 - Fill a cart (Priority: P1)

A signed-in customer adds products to their cart from the product page, changes quantities and removes lines in the cart. The cart is still there on their next visit and on another device.

**Why this priority**: Nothing can be ordered without it.

**Independent Test**: As a customer, add 2 of one product and 1 of another, change the first to 3, remove the second, sign out and in again: the cart holds 3 of the first product with its current price and total.

**Acceptance Scenarios**:

1. **Given** an in-stock product, **When** a customer adds it with a quantity, **Then** the cart shows a line with the product's name, SKU, unit price, quantity and line total, plus the cart total in the product's currency. The top bar shows the number of units in the cart.
2. **Given** a product already in the cart, **When** it is added again, **Then** its line's quantity grows; no second line is created.
3. **Given** a cart with products in one currency, **When** the customer adds a product in another currency, **Then** it is refused with a message saying that a cart holds one currency and naming the cart's currency, and the cart is unchanged.
4. **Given** a quantity above what the shop has available, **When** it is added or set, **Then** it is refused with a message giving the available quantity.
5. **Given** a zero, negative or fractional quantity, or a quantity above 999, **When** it is submitted, **Then** it is refused with a validation error.
6. **Given** a product that was archived or sold out after it was added, **When** the customer opens the cart, **Then** that line is marked unavailable and the cart can't be ordered until the line is removed or becomes available again.
7. **Given** a product whose price changed after it was added, **When** the customer opens the cart, **Then** the line shows the current price.
8. **Given** a visitor who is not signed in, **When** they open the cart or try to add a product, **Then** they are asked to sign in.

---

### User Story 2 - Place an order (Priority: P1)

A customer places their cart as an order. The shop's stock is reserved for it, and the customer sees whether it went through.

**Why this priority**: This is the reason Order exists.

**Independent Test**: With 5 units in stock, order 3: the order shows as Confirmed, the product's available quantity drops to 2, and the cart is empty. Order 3 more of the same product: the cart refuses it, since only 2 are available.

**Acceptance Scenarios**:

1. **Given** a cart whose lines are all available, **When** the customer places it, **Then** an order is created with a number unique in the shop. It copies each line's SKU, name, unit price, quantity and line total, plus the order total and currency. The cart is emptied, and the customer is taken to the order, which shows as "Waiting for stock".
2. **Given** a placed order, **When** Inventory reserves every line, **Then** the order shows as Confirmed within a few seconds, and the shop's available quantity of each product drops by the line's quantity.
3. **Given** a placed order with a line the shop can no longer cover (another order took the stock first), **When** Inventory answers, **Then** nothing is reserved, the order shows as Rejected with the lines that were short, and the stock is unchanged.
4. **Given** an empty cart or a cart with an unavailable line, **When** the customer tries to place it, **Then** it is refused with a rule error.
5. **Given** the same placement submitted twice (a double click or a network retry), **When** both arrive, **Then** only one order is created.
6. **Given** a product whose available quantity drops to zero because of reservations, **When** customers browse, **Then** it leaves the storefront as if it were out of stock. It returns when a reservation is released or stock is received.

---

### User Story 3 - See my orders (Priority: P1)

A customer sees the orders they placed in this shop, newest first, and opens one to see its lines and status.

**Why this priority**: A customer needs to know what they ordered and whether it went through.

**Independent Test**: Place two orders, open My orders: both are listed newest first with number, date, status and total; open one to see its lines.

**Acceptance Scenarios**:

1. **Given** a customer with orders, **When** they open My orders, **Then** they see their orders in this shop only, newest first, with number, date, status, item count and total. The list is paged like every other table.
2. **Given** an order, **When** the customer opens it, **Then** they see its number, date, status, lines (SKU, name, unit price, quantity, line total) and total, as they were when it was placed.
3. **Given** another customer's order, or an order of another shop, **When** a customer opens its address, **Then** it is not found.

---

### User Story 4 - Staff see and cancel orders (Priority: P1)

Staff see every order of their shop, search and filter them, and open one. A Manager cancels a confirmed order, which releases its stock.

**Why this priority**: The shop has to see what was ordered, and must be able to undo an order it can't fulfil.

**Independent Test**: As the demo admin, open Orders, filter by Confirmed, search an order number, open it and cancel it: it shows as Cancelled and the product's available quantity grows back.

**Acceptance Scenarios**:

1. **Given** orders in the shop, **When** a Viewer opens Orders, **Then** they see number, date, customer email, status, item count and total. The list is paged with the shared table and offers a status filter and an explicit search on order number or customer email.
2. **Given** an order, **When** staff open it, **Then** they see its customer, date, status, lines and total.
3. **Given** a Confirmed order, **When** a Manager cancels it, **Then** it shows as Cancelled, its reservation is released, and the available quantity of each product grows back within a few seconds.
4. **Given** an order that is Waiting for stock, Rejected or already Cancelled, **When** a Manager tries to cancel it, **Then** it is refused with a rule error, and the cancel action is not offered.
5. **Given** a Viewer, **When** they open an order, **Then** they see no cancel action, and the route refuses cancelling with 403.

---

### User Story 5 - Reservations in Inventory (Priority: P1)

Inventory sets stock aside for an order. A reservation is all or nothing, and staff see how much of each product is reserved.

**Why this priority**: Without it, two customers could buy the same last unit.

**Independent Test**: Receive 5, place an order for 3: Stock shows 5 on hand, 3 reserved, 2 available for that product. Cancel the order: 0 reserved, 5 available.

**Acceptance Scenarios**:

1. **Given** an order's lines, **When** Inventory reserves them, **Then** it reserves every line or none: available (on hand minus reserved, across the shop's warehouses) must cover each line.
2. **Given** two orders racing for the last units, **When** both are reserved, **Then** at most one succeeds and reserved never exceeds on hand.
3. **Given** a reservation, **When** its order is cancelled, **Then** the reservation is released once, even if the release is delivered again.
4. **Given** reserved stock, **When** an Operator adjusts stock down so that on hand would fall below what is reserved, **Then** it is refused with a rule error saying how many units are reserved.
5. **Given** the Stock page, **When** staff look at a product, **Then** they see its reserved and available quantities next to on hand.

---

### User Story 6 - Order roles (Priority: P2)

Order knows the shop's users from Identity, gives a new shop's first admin the Manager role, and lets a Manager give and remove Order roles on the Access page.

**Why this priority**: Without it, no staff user can use Order. It follows the pattern of Product and Inventory.

**Independent Test**: Create a shop: its admin can open and cancel orders. Give a staff user Viewer on the Access page's Order tab: they can see orders but not cancel them.

**Acceptance Scenarios**:

1. **Given** a new shop, **When** its first admin calls Order, **Then** they hold the Manager role.
2. **Given** a Manager, **When** they give or remove Viewer or Manager on the Access page's Order tab, **Then** it takes effect on that user's next request.
3. **Given** a disabled user, **When** they call Order, **Then** they have no Order permissions.
4. **Given** every customer, **When** they call Order, **Then** they hold the fixed customer permissions: manage their own cart, place orders and see their own orders.
5. **Given** a staff user with no Order role, or the platform admin, **When** they call any Order route except the lookups, **Then** they are refused with 403.

---

### Edge Cases

- **Inventory slow or down**: an order stays Waiting for stock until Inventory answers. The answer is delivered when Inventory is back, through the outbox and the queue. Timeouts belong to the saga in phase 3.
- **Product events arrive late**: right after a product is created or gets stock, Order may not know it yet, so adding it is refused as unavailable and works once the events arrive, within a few seconds.
- **Price changes between cart and order**: the order copies the price from Order's product copy at the moment it is placed. The customer saw that price in the cart unless it changed in the seconds between.
- **The same reservation or release delivered twice**: applied once.
- **Order cancelled while Waiting for stock**: not offered and refused. The state lasts seconds, and cancelling a Confirmed order covers the need.
- **A customer disabled after placing orders**: their orders stay visible to staff.
- **Archived product with reservations**: the reservations stay until their orders are cancelled.
- **Existing products and stock before Order**: Order starts with no copy of them; see Assumptions.

## Requirements *(mandatory)*

### Functional Requirements

**Service and access**

- **FR-001**: Order MUST be its own service with its own database, reachable through the gateway under `/api/order/` from both the backoffice and the storefront. It MUST follow every merge gate of the constitution (no-roles route test, codegen guard, test cleanup check, image-pin check).
- **FR-002**: Order MUST define the staff roles Viewer (see orders) and Manager (Viewer's rights plus cancel orders, and view and assign Order roles).
- **FR-003**: Every customer MUST hold a fixed permission set defined in code: manage their own cart, place orders, see their own orders. These permissions MUST NOT be given to staff roles.
- **FR-004**: Order MUST keep a local copy of the shop's users (staff and customers, with email) from Identity's messages. It MUST give a new shop's first admin the Manager role, and offer role assignment and removal with the same rules and error shapes as Product and Inventory. The platform admin MUST get no Order permissions.
- **FR-005**: The backoffice Access page MUST gain an Order tab with no other change.

**Product copy**

- **FR-006**: Order MUST keep a local copy of each shop's products (id, SKU, name, price, currency, active or archived) from Product's messages, and each product's available quantity from Inventory's messages. Both MUST be applied idempotently and independent of arrival order.

**Cart**

- **FR-007**: Each customer MUST have at most one cart per shop, stored by Order, holding lines of product and whole quantity (1 to 999).
- **FR-008**: Adding and setting quantities MUST accept only active products the copy knows, with available quantity covering the line, in the cart's currency. A cart's currency is that of its lines; an empty cart takes the currency of the first product added.
- **FR-009**: Reading the cart MUST show each line with its current name, SKU, unit price and line total from the copy, a per-line availability flag, the cart total and currency, and whether the cart can be ordered.

**Orders**

- **FR-010**: Placing an order MUST create it from the cart in one step: a shop-unique order number, the customer, the time, lines that copy SKU, name, unit price, quantity and line total, the total and the currency. The order MUST start in the state Waiting for stock, and the cart MUST be emptied in the same transaction.
- **FR-011**: Placing MUST be safe to retry: a repeated submission with the same key MUST answer the first order and MUST NOT create a second.
- **FR-012**: Placing an order MUST ask Inventory to reserve its lines through a message. Inventory's answer MUST move the order to Confirmed or Rejected; a Rejected order MUST record which lines were short.
- **FR-013**: A Manager MUST be able to cancel a Confirmed order. Cancelling MUST move it to Cancelled and ask Inventory to release its reservation. Every other state MUST refuse cancelling with a rule error.
- **FR-014**: Order states MUST come from a lookup (`waiting-for-stock`, `confirmed`, `rejected`, `cancelled`), and each state change MUST record its time.
- **FR-015**: Order MUST offer a paged staff list of the shop's orders, with a status filter, explicit search on order number or customer email, and screen and item action flags. It MUST also offer a staff detail, and a paged list and detail of the calling customer's own orders. Another customer's or shop's order MUST be not found.

**Reservations (Inventory)**

- **FR-016**: Inventory MUST keep, per product, a reserved quantity next to on hand, and a reservation per order with its lines. Available is on hand minus reserved.
- **FR-017**: Reserving MUST be all or nothing, MUST never let reserved exceed on hand, and MUST be serialized with receipts and adjustments of the same products. Repeating a reservation or a release for the same order MUST have no further effect.
- **FR-018**: An adjustment MUST be refused if it would take a product's on hand below its reserved quantity.
- **FR-019**: Inventory MUST publish each product's available quantity whenever on hand or reserved changes, with a version that increases with every change.
- **FR-020**: Inventory's stock list MUST show reserved and available per product next to on hand.

**Storefront availability (Product)**

- **FR-021**: Product MUST decide whether a product is in stock from its available quantity rather than its on hand, so that fully reserved products leave the storefront.

**Storefront**

- **FR-022**: The storefront MUST offer:
  - a quantity and an Add to cart action on the product page for signed-in customers;
  - a cart count in the top bar;
  - a Cart page (lines, quantities, remove, total, Place order);
  - a My orders page with the shared table;
  - an order page.

  They MUST use the storefront's design system (037).

**Backoffice**

- **FR-023**: The backoffice MUST offer:
  - an Orders page with the shared table, status filter and explicit search;
  - an order page with a Cancel action shown only when its flag allows;
  - reserved and available columns on Stock.

  Orders is in every staff user's menu, and a user without Order permissions sees the no-access state.
- **FR-024**: Every page MUST take its options and labels from the API (lookups), with no lists of its own.

**Delivery**

- **FR-025**: The feature MUST be delivered as many small pull requests, each one kind of change, as `tasks.md` numbers them (constitution v1.8.0).

### Key Entities

- **Product copy (Order)**: Order's read-only view of a shop's product: id, SKU, name, price, currency, state, available quantity, versions.
- **Cart**: one customer's lines before ordering: product and quantity. Its currency follows its lines.
- **Order**: a placed purchase: shop-unique number, customer, time, state, currency, total, state times, lines.
- **Order line**: a copy at placement time of SKU, name, unit price, quantity and line total. A Rejected order also records the line's short quantity.
- **Reservation (Inventory)**: stock set aside for one order: its lines and whether it is held or released.
- **Product stock (Inventory)**: on hand and reserved per product. Available is their difference.
- **Order role**: Viewer or Manager, given per user per shop.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A customer can go from a product page to a placed order in under 1 minute.
- **SC-002**: A placed order shows as Confirmed or Rejected within 5 seconds while every service is running.
- **SC-003**: Under concurrent orders for the same product, reserved never exceeds on hand, and the number of Confirmed units equals the units reserved, as checked by automated tests.
- **SC-004**: 0 duplicate orders from repeated submissions, and 0 double reservations or releases from redelivered messages, as checked by automated tests.
- **SC-005**: A cancelled order's units are available to other customers within 5 seconds.
- **SC-006**: No customer can see or change another customer's cart or orders, and every Order route refuses a user without the needed permission (403), as checked by automated tests.
- **SC-007**: No pull request of this feature mixes a database change with a route, message or page change.
- **SC-008**: The existing Identity, Product, Inventory, gateway, backoffice, storefront and end-to-end checks still pass.

## Assumptions

- **Phase 3 items**: payment, the saga with its timeouts, automatic cancellation of unpaid orders, and compensation are out of scope. An order that is Confirmed waits until staff cancel it.
- **Out of scope**: fulfilment, shipping, picking a warehouse and issuing stock out of the ledger come with Shipping. A reservation is per product across the shop's warehouses, not per warehouse.
- **Customer actions**: customers can't cancel their own orders in this feature; staff can.
- **No checkout details**: there is no delivery address, taxes, discounts or shipping cost. The order total is the sum of its lines.
- **Order numbers**: per shop and sequential, starting at 1001, shown as `#1001`.
- **Cart lifetime**: carts don't expire.
- **No replay**: messages published before Order's queue existed are not replayed. After the product-copy pull request merges, the dev stack is reset once with the owner's approval, as with Inventory (030), so every product and its stock reaches Order through the events.
- **Lists**: Order's lists page and search like the other services' lists (keyset paging, exact order number or email prefix search, optional total) and use the shared table (035, 037).
