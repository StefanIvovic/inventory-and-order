# Feature Specification: Inventory product search

**Feature Branch**: `031-inventory-product-search/01-spec` (one branch per pull request, `031-inventory-product-search/NN-step`)

**Created**: 2026-12-09

**Status**: Draft

**Input**: User description: "Inventory product search for receiving stock. Today the backoffice Receive stock dialog (feature 030, phase 35) finds products by calling Product's staff list (/api/product/products?status=active), so a user with only an Inventory role (Operator) gets "Products could not be searched." and cannot receive stock unless also given a Product role. Owner decision 2026-12-09: a screen must not call another service's API for data; Inventory must serve the product search from its own event-synced product copy (product_copies: id, SKU, name, archived status, version, kept in step by ProductCreated/ProductUpdated/ProductArchived events). Scope: an Inventory endpoint to search active products by SKU or name (explicit search, cursor paging, small page), allowed for users who may receive stock (Operator and Manager; decide whether Viewer may search); the Receive stock dialog switches to it; archived products are never offered; a product created moments ago may not be found until Inventory's copy catches up, which the dialog may say. No Product role is needed to receive stock afterwards. Out of scope: changing Product's API or the first-stock flow in the product dialog."

## User Scenarios & Testing *(mandatory)*

The users are a tenant's warehouse staff in the backoffice. Feature 030 lets them receive stock, but the Receive stock screen finds the product by asking the Product service. Product answers only people with a Product role. So a warehouse worker who was given only an Inventory role cannot pick a product and cannot receive anything. This feature makes Inventory answer that search itself, from the product list it already keeps up to date, so Inventory roles alone are enough.

### User Story 1 - Receive stock with only an Inventory role (Priority: P1)

An Operator who has no Product role opens Receive stock, searches for a product by SKU or name, picks it, and receives stock.

**Why this priority**: This is the problem the feature exists to solve. Today this user is blocked.

**Independent Test**: Give a staff user the Inventory Operator role and no Product role. They receive 5 units of an active product through the Receive stock screen, and the stock shows 5.

**Acceptance Scenarios**:

1. **Given** an Operator with no Product role, **When** they search for an active product's SKU on the Receive stock screen, **Then** the product is offered, and receiving stock for it succeeds.
2. **Given** a Manager with no Product role, **When** they do the same, **Then** it works the same way.
3. **Given** any Receive stock search, **When** it runs, **Then** it asks only Inventory, never the Product service.

---

### User Story 2 - Find the right product (Priority: P1)

A user types part of a SKU or a product name, runs the search, and gets the matching active products, a few at a time.

**Why this priority**: Picking the wrong product records stock against it, so the search must find the right one and never offer one that cannot take stock.

**Independent Test**: With products `MUG-RED` "Red mug", `MUG-BLUE` "Blue mug" and archived `MUG-OLD`, search "mug": the two active ones are offered, the archived one is not.

**Acceptance Scenarios**:

1. **Given** active products, **When** the user searches by the start of a SKU or the start of a name, ignoring case, **Then** the matching products are offered with SKU and name.
2. **Given** an archived product, **When** a search matches it, **Then** it is not offered. Once it is restored, it is offered again.
3. **Given** more matches than fit on one page, **When** the user asks for more, **Then** the next matches follow, without repeats or gaps.
4. **Given** the search box, **When** the user types, **Then** nothing is searched until they press Enter or the search button.
5. **Given** a search with no matches, **When** it finishes, **Then** the screen says no active product matches, and notes that a product created moments ago can take a few seconds to appear.
6. **Given** another tenant's products, **When** a user searches, **Then** they are never offered.

---

### User Story 3 - Search follows product changes (Priority: P2)

When a product is created, renamed or archived in the Product service, the search reflects it shortly after.

**Why this priority**: The search reads Inventory's own copy of the products, so it must follow Product's changes to be trusted.

**Independent Test**: Create a product, then rename it, then archive it, and search after each step. Within 5 seconds the search shows the new product, then the new name, then no longer offers it.

**Acceptance Scenarios**:

1. **Given** a product just created in Product, **When** Inventory has learned of it, **Then** the search offers it.
2. **Given** a product renamed or with a changed SKU, **When** Inventory has learned of the change, **Then** the search matches and shows the new values, not the old ones.
3. **Given** changes that reach Inventory out of order, **When** an older change arrives after a newer one, **Then** the search keeps showing the newer values.

---

### Edge Cases

- **Empty search**: running the search with nothing typed lists active products from the start, a page at a time, so a user can browse.
- **Product service down**: the search still works, because it does not depend on Product being available.
- **A product created moments ago**: it may not be found for a few seconds. The screen's no-match message says so, and searching again finds it.
- **Archived between search and save**: a product archived after it was offered is refused when the receipt is saved, with the existing "product archived" message.
- **Long or odd search text**: the text is limited to the length of a name. Characters with a special meaning in searches are matched literally.
- **No Inventory role**: the search is refused like any other Inventory screen.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Inventory MUST offer a product search over its own copy of the tenant's products. It returns each match's product id, SKU and name.
- **FR-002**: The search MUST return active products only. It never returns archived products or products of another tenant.
- **FR-003**: The search MUST match the search text, ignoring case, against the start of the SKU or the start of the name. Empty text matches every active product.
- **FR-004**: Results MUST be ordered by SKU and returned a page at a time, with a way to ask for the next page that never repeats or skips a product. A page holds 10 by default and at most 100.
- **FR-005**: Any user with an Inventory role (Viewer, Operator or Manager) MAY search. Others MUST be refused.
- **FR-006**: The Receive stock screen MUST use Inventory's search and MUST NOT call the Product service for anything.
- **FR-007**: After this feature, a user MUST be able to receive stock with Inventory roles alone.
- **FR-008**: The Receive stock screen MUST search only on Enter or the search button. Its no-match message MUST say that a product created moments ago can take a few seconds to appear.
- **FR-009**: The search MUST reflect product creations, changes and archiving that Inventory has received, and MUST ignore an older change that arrives after a newer one.
- **FR-010**: The search text MUST be limited to 200 characters. Longer text is refused as invalid.

### Key Entities

- **Product copy**: Inventory's record of a product it learned about from Product: product id, SKU, name, whether it is active, and the version of the last change applied. It already exists (feature 030). This feature reads it and adds no new data.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A staff user with only the Inventory Operator role receives stock through the Receive stock screen, start to finish, without being refused anywhere.
- **SC-002**: A product created, renamed or archived in Product shows that change in the search within 5 seconds in normal operation.
- **SC-003**: With 100,000 products in a tenant, a search page answers in under 1 second.
- **SC-004**: An archived product is never offered by the search, in any test.
- **SC-005**: The Receive stock screen sends no requests to the Product service.

## Assumptions

- **Viewer may search** (FR-005): Viewers already see SKUs and product names on the Stock page, so the search shows them nothing new, and one rule for every Inventory role keeps it simple. Only receiving itself stays limited to Operator and Manager, as in feature 030.
- **Matching**: start of the SKU or start of the name, the same as the Stock and Warehouses pages' search, so users meet one way of searching in Inventory. Searching for a word in the middle of a name is not offered anywhere yet (trigram search is a separate follow-up).
- **Page size**: 10 by default suits a picker, and 100 at most is the same limit as the other Inventory lists.
- **Delay**: Inventory's copy lags Product by well under a second in normal operation. Messages are stored before they are sent and retried, so a change is delayed, never lost.
- **Out of scope**: Product's API, the first-stock section of the product dialog (it already knows the product it just created), and a search of products with stock (the Stock page covers that).
- **Delivery**: as small pull requests, one kind of change each, following the constitution, with the first being this spec.
