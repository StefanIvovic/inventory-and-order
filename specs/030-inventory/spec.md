# Feature Specification: Inventory

**Feature Branch**: `030-inventory/01-spec` (one branch per pull request, `030-inventory/NN-step`)

**Created**: 2026-12-02

**Status**: Draft

**Input**: User description: "Feature 030 inventory. The Inventory service tracks how many units of each product SKU each warehouse holds, per tenant. Owner decisions (2026-12-02): a tenant can have several warehouses (code, name, address); staff create, rename and deactivate them, and a deactivated warehouse cannot receive stock. Stock is a ledger: every change is an entry (received, or adjusted with a reason) and on-hand per SKU per warehouse is their sum, kept in a stored total. Product stays the owner of product definitions (SKU, name, price, currency); Inventory owns quantities only and keeps a local copy of the tenant's SKUs from Product's events, so stock can only be recorded for SKUs Product knows. Inventory publishes stock changes as integration events. Product keeps track of which products have stock, and the storefront shows only in-stock products; a product with no stock is visible to staff only. One backoffice add-product screen creates the product and receives its first stock together (the client calls both services; no service-to-service chain). Roles: Viewer (sees warehouses and stock), Operator (also receives and adjusts stock), Manager (also manages warehouses and assigns Inventory roles); Inventory keeps local users from Identity events like Product does, and a new tenant's first admin gets Manager. Reservations are out of scope until Order. Backoffice gets Warehouses and Stock pages. Constitution v1.8.0: delivered as many small PRs, never mixing kinds of change."

## User Scenarios & Testing *(mandatory)*

The users are a tenant's staff in the backoffice and, indirectly, its customers in the storefront. Today staff define products (027, 028) and customers see every active product (029), whether or not the shop has any. This feature adds the stock behind the products: where it is, how much there is, and why it changed. Customers then see only what the shop can actually sell.

### User Story 1 - Manage warehouses (Priority: P1)

A Manager adds the tenant's warehouses, renames them or changes their address, and deactivates one that is no longer used.

**Why this priority**: Stock always lives in a warehouse, so nothing else works without one.

**Independent Test**: As the demo admin, create two warehouses, rename one, deactivate the other, and see both in the list with their state.

**Acceptance Scenarios**:

1. **Given** a Manager, **When** they create a warehouse with a code, a name and an address, **Then** it appears in the list as active.
2. **Given** an existing code in the same tenant, ignoring case, **When** another warehouse is created with it, **Then** the answer is a conflict and nothing is created. The same code in another tenant is allowed.
3. **Given** a warehouse, **When** a Manager changes its name or address, **Then** the change is saved; its code never changes.
4. **Given** a warehouse that holds no stock, **When** a Manager deactivates it, **Then** it shows as inactive and can no longer receive stock.
5. **Given** a warehouse that still holds stock, **When** a Manager deactivates it, **Then** the answer is refused with a rule error and the warehouse stays active.
6. **Given** a Viewer or an Operator, **When** they open the warehouses, **Then** they see the list but no create, edit or deactivate actions, and the routes refuse those actions with 403.

---

### User Story 2 - Receive and adjust stock (Priority: P1)

An Operator records goods arriving in a warehouse, and corrects stock when units are damaged, lost or miscounted, giving a reason.

**Why this priority**: This is the reason Inventory exists, and the storefront's in-stock rule depends on it.

**Independent Test**: Receive 10 units of a product's SKU in a warehouse, adjust −3 as damaged, and see on-hand 7 with both entries in the history.

**Acceptance Scenarios**:

1. **Given** an active warehouse and a SKU that Product knows, **When** an Operator receives a positive whole quantity, **Then** a "received" entry is recorded and on-hand grows by that quantity.
2. **Given** stock on hand, **When** an Operator adjusts by a positive or negative whole quantity with a reason, **Then** an "adjusted" entry with that reason is recorded and on-hand changes by that quantity.
3. **Given** an adjustment that would take on-hand below zero, **When** it is submitted, **Then** it is refused with a rule error and nothing changes.
4. **Given** a zero or fractional quantity, an unknown reason, or a missing warehouse or SKU, **When** it is submitted, **Then** it is refused with a validation error.
5. **Given** a deactivated warehouse, **When** stock is received there, **Then** it is refused with a rule error.
6. **Given** a SKU Product doesn't know for this tenant, or an archived product, **When** stock is received for it, **Then** it is refused; an archived product's stock can still be adjusted down.
7. **Given** a Viewer, **When** they try to receive or adjust, **Then** they are refused with 403.

---

### User Story 3 - See stock and its history (Priority: P1)

Staff see how much of each SKU every warehouse holds, and the entries that explain it.

**Why this priority**: Staff need to trust the numbers before they act on them.

**Independent Test**: As a Viewer, open Stock, filter by warehouse, search a SKU, and open its history.

**Acceptance Scenarios**:

1. **Given** stock in several warehouses, **When** a Viewer opens Stock, **Then** they see one row per SKU and warehouse with SKU, product name, warehouse and on-hand, paged with sizes 10, 25 and 50 (default 25) and a total.
2. **Given** a warehouse filter or a search text, **When** the Viewer applies it with Enter or the search button, **Then** only matching rows are shown; typing alone never searches.
3. **Given** a row, **When** the Viewer opens its history, **Then** they see its entries newest first, each with time, kind, quantity, reason when adjusted, the resulting on-hand and who made it.
4. **Given** the entries of a row, **When** they are summed, **Then** the sum equals the on-hand shown.

---

### User Story 4 - Customers see only products in stock (Priority: P1)

The storefront shows a product only while at least one active warehouse of the shop holds a unit of it. Staff keep seeing every product in the backoffice.

**Why this priority**: The owner's goal: shoppers must not see products the shop can't sell.

**Independent Test**: Create a product in the backoffice: it doesn't appear in the storefront. Receive stock for it: it appears. Adjust it to zero: it disappears again.

**Acceptance Scenarios**:

1. **Given** an active product with no stock, **When** a customer browses or opens its address, **Then** it isn't listed and its page says it isn't available.
2. **Given** stock received for it, **When** the customer reloads, **Then** it is listed, within a few seconds of the receipt.
3. **Given** its stock taken to zero in every warehouse, **When** the customer reloads, **Then** it is no longer listed.
4. **Given** any product, **When** staff open the backoffice product list, **Then** it is shown whatever its stock.

---

### User Story 5 - Add a product with its first stock (Priority: P2)

On one backoffice screen, a user who may both create products and receive stock enters the product and its first quantity and warehouse, and saves once.

**Why this priority**: It saves a second trip for the common case, but the two separate screens already allow the same result.

**Independent Test**: Use the screen to add a product with 5 units in a warehouse; the product appears in the backoffice, in Stock with 5, and in the storefront.

**Acceptance Scenarios**:

1. **Given** the screen filled in, **When** the user saves, **Then** the product is created, then its first stock is received, and the user sees both results.
2. **Given** the product was created but receiving stock failed, **When** the screen reports it, **Then** it says the product exists without stock and offers to retry receiving only, never creating the product twice.
3. **Given** a user who may create products but not receive stock, **When** they open product creation, **Then** the first-stock fields are not offered.

---

### User Story 6 - Inventory roles (Priority: P2)

Inventory knows the tenant's users from Identity, gives a new tenant's first admin the Manager role, and lets a Manager assign and remove Inventory roles.

**Why this priority**: Without it, nobody can use Inventory; it follows the pattern Product already uses (026).

**Independent Test**: Create a tenant: its admin can manage warehouses. Assign Viewer to a staff user: they can see stock but not receive it.

**Acceptance Scenarios**:

1. **Given** a new tenant, **When** its first admin calls Inventory, **Then** they hold the Manager role.
2. **Given** a Manager, **When** they assign or remove Viewer, Operator or Manager for a staff user of their tenant, **Then** it takes effect on that user's next request.
3. **Given** a disabled user, **When** they call Inventory, **Then** they have no Inventory permissions.
4. **Given** a customer or a staff user with no Inventory role, **When** they call any Inventory route except the lookups (open to any signed-in user, as in Product), **Then** they are refused with 403.

---

### Edge Cases

- **Product events arrive late**: right after a product is created, Inventory may not know its SKU yet. A receipt for it is refused as unknown; the add-product screen retries for a short time before reporting the failure.
- **Product renamed**: Inventory's copy of the name follows Product's update events; the ledger keeps SKUs, not names.
- **Product archived with stock**: the stock remains and can be adjusted down; the product leaves the storefront because Product archived it, not because of stock.
- **Two receipts for the same row at once**: both are recorded and on-hand equals the sum of all entries.
- **The same receipt submitted twice** (for example a double click or a network retry): only one entry is recorded.
- **Inventory down**: the backoffice Warehouses and Stock pages show an error with a retry; Product and the storefront keep working with the stock state they last received.
- **Existing products before Inventory**: Inventory starts with no copy of them; see Assumptions.

## Requirements *(mandatory)*

### Functional Requirements

**Service and access**

- **FR-001**: Inventory MUST be its own service with its own database, reachable through the gateway under `/api/inventory/`, and MUST follow every merge gate of the constitution (no-roles route test, codegen guard, test cleanup check, image-pin check).
- **FR-002**: Inventory MUST define the roles Viewer, Operator and Manager. Viewer: see warehouses and stock. Operator: Viewer's rights plus receive and adjust stock. Manager: Operator's rights plus manage warehouses and view and assign Inventory roles.
- **FR-003**: Inventory MUST keep a local copy of the tenant's users from Identity's tenant-created, user-registered and user-disabled messages, give a new tenant's first admin the Manager role, and offer role assignment and removal with the same rules and error shapes as Product (026).
- **FR-004**: Customers and the platform admin MUST get no Inventory permissions.

**Warehouses**

- **FR-005**: A warehouse MUST have a code (required, unique in its tenant ignoring case, never changed), a name (required), an address (required, free text) and a state (active or inactive) from a lookup.
- **FR-006**: Managers MUST be able to create a warehouse, change its name and address, and deactivate it. Deactivating a warehouse that holds stock MUST be refused.
- **FR-007**: Inventory MUST offer a paged list of warehouses with search on code or name, a state filter, and screen and item action flags.

**Product copy**

- **FR-008**: Inventory MUST keep a local copy of each tenant's products (id, SKU, name, state) built only from Product's created, updated, archived and restored messages, idempotently and independent of arrival order.

**Stock ledger**

- **FR-009**: Every stock change MUST be stored as an entry that is never edited or deleted: kind (received or adjusted, from a lookup), warehouse, SKU, whole-number quantity, reason when adjusted (from a lookup: damaged, lost, count correction, other), time, the user who made it, and the resulting on-hand.
- **FR-010**: On-hand per SKU and warehouse MUST be stored and MUST always equal the sum of its entries, also under concurrent changes.
- **FR-011**: Receiving MUST accept only positive quantities, active warehouses, and SKUs of active products the tenant has.
- **FR-012**: Adjusting MUST accept a non-zero quantity and a reason, and MUST refuse a result below zero.
- **FR-013**: Receiving and adjusting MUST be safe to retry: a repeated submission of the same change MUST NOT record a second entry.
- **FR-014**: Inventory MUST offer a paged stock list (SKU, product name, warehouse, on-hand) with search on SKU or name and a warehouse filter, and a paged history per SKU and warehouse, newest first.

**Events and storefront**

- **FR-015**: Every stock change MUST publish an integration event from Inventory's contracts package with the tenant, SKU, product id, warehouse, the new on-hand in that warehouse, and the new total across all the tenant's warehouses (equal to the total across active ones, because only an empty warehouse can be deactivated), through Inventory's own exchange.
- **FR-016**: Product MUST keep, per product, whether it is in stock, from Inventory's events, idempotently and without going backwards when events arrive out of order.
- **FR-017**: Product's customer catalog list and detail MUST return only active products that are in stock; staff product routes MUST be unchanged.

**Backoffice**

- **FR-018**: The backoffice MUST have a Warehouses page and a Stock page (with the history and the receive and adjust actions), with explicit search and the existing paging behaviour. Like Products and Currencies, they are in every staff user's menu, and a user without Inventory permissions sees the page's no-access state.
- **FR-019**: The backoffice product creation MUST offer optional first-stock fields (warehouse and quantity) to users who may also receive stock, creating the product first and then receiving the stock, as described in User Story 5.
- **FR-020**: Every page MUST take its options and labels from the API (lookups, warehouses), with no lists of its own.

**Delivery**

- **FR-021**: The feature MUST be delivered as many small pull requests, each one kind of change, as `tasks.md` numbers them (constitution v1.8.0).

### Key Entities

- **Warehouse**: a place where a tenant keeps stock: code, name, address, state.
- **Product copy**: Inventory's read-only view of a tenant's product: id, SKU, name, state.
- **Stock level**: the on-hand quantity of one SKU in one warehouse.
- **Stock entry**: one immutable change to a stock level: kind, quantity, reason, time, user, resulting on-hand.
- **Inventory role**: Viewer, Operator or Manager, assigned per user per tenant.
- **Product availability**: Product's per-product in-stock flag, kept from Inventory's events.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: For every SKU and warehouse, on-hand equals the sum of its entries after any sequence of changes, including concurrent ones, as checked by automated tests.
- **SC-002**: A product becomes visible in the storefront within 5 seconds of its first stock being received, and disappears within 5 seconds of its stock reaching zero.
- **SC-003**: 0 products without stock are visible to customers through the storefront pages or routes.
- **SC-004**: A staff user can receive stock for a product in under 30 seconds from opening the Stock page.
- **SC-005**: Every Inventory route refuses a user with no Inventory role (403), and every action route refuses a role that lacks it, as checked by automated tests.
- **SC-006**: No pull request of this feature mixes a database change with a route, event or page change.
- **SC-007**: The existing Identity, Product, gateway, backoffice, storefront and end-to-end checks still pass.

## Assumptions

- Quantities are whole units; units of measure, lots, serial numbers and expiry dates are out of scope.
- Reservations, transfers between warehouses and stock counts as a workflow are out of scope; reservations come with Order.
- A deactivated warehouse can't be reactivated in this feature; its stock must be adjusted to zero first.
- Roles are assigned through the API, as with Product; a backoffice section for assigning service roles is a later feature.
- Messages published before Inventory's queue existed are not replayed. After this feature merges, the dev stack is reset once with the owner's approval so that every product is created again through the events; this follows the "no backfill" decision of 025.
- Existing products have no stock, so the storefront shows nothing until staff receive stock; there is no demo product seed today, and none is added.
- Inventory's warehouse and stock lists page and search like Product's lists (keyset paging, prefix search, optional total).
