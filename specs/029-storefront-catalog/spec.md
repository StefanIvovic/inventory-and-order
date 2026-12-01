# Feature Specification: Storefront Catalog for Signed-in Customers

**Feature Branch**: `029-storefront-catalog`

**Created**: 2026-12-01

**Status**: Draft

**Input**: User description: "029 storefront-catalog: the storefront catalog for signed-in customers, accepted by the owner on 2026-12-01. Product gives customers a fixed default permission set defined in its code (constitution VI), including viewing the catalog; staff routes stay staff-only. A new customer route in Product (for example GET /catalog/products and GET /catalog/products/{id}) returns active products only, with SKU, name, price with currency, and, on the detail, the description; no staff action flags and no archived products; a customer of another tenant gets 404. Anonymous visitors cannot browse: every /api/** route still needs a gateway session. In the storefront under /shop/<tenant>/: a Products page with a paged list (page sizes 10/25/50, default 25), search on Enter or a button only, and a product page with the description. A signed-out visitor is asked to sign in. No cart (that comes with Order). Tests: Product's no-roles route test covers the new routes as customer routes, unit tests in the Node image for the storefront, and an e2e spec in the throwaway e2e-test project."

## User Scenarios & Testing *(mandatory)*

The users are a tenant's customers in its storefront, at `/shop/<tenant>/`. Today they can register, sign in and see their account, but not what the shop sells. Staff manage the catalog in the backoffice since 028. This feature lets customers see it.

### User Story 1 - Browse and search the catalog (Priority: P1)

A signed-in customer opens Products in the shop, sees the products on sale in pages, and searches them.

**Why this priority**: Seeing what the shop sells is the first thing a customer needs, and everything later (cart, orders) builds on it.

**Independent Test**: Register as a customer in the demo shop, open Products, page through, and search for a product by name.

**Acceptance Scenarios**:

1. **Given** a shop with products, **When** a signed-in customer opens Products, **Then** they see the shop's active products sorted by SKU, each with SKU, name and price with its currency, 25 per page with a total, a way to choose 10, 25 or 50, and next and previous.
2. **Given** archived products, **When** the list is shown, **Then** none of them appears, and the total doesn't count them.
3. **Given** a search text, **When** the customer presses Enter or the search button, **Then** only matching products are shown; typing alone never searches.
4. **Given** no matching products, **When** the list is empty, **Then** the page says so, and offers to clear the search when one is active.
5. **Given** a signed-out visitor, **When** they open Products, **Then** the page asks them to sign in and loads nothing.

---

### User Story 2 - See one product (Priority: P1)

A signed-in customer opens a product from the list and sees its full details.

**Why this priority**: The description is only on the product's own page; customers need it to decide.

**Independent Test**: From the list, open a product, see its description, and go back to the list.

**Acceptance Scenarios**:

1. **Given** the list, **When** the customer opens a product, **Then** they see its name, SKU, price with currency and description, and a way back to the list.
2. **Given** a product without a description, **When** it is shown, **Then** the page shows the other fields and no empty description block.
3. **Given** a product that is archived, unknown, or belongs to another shop, **When** the customer opens its address, **Then** the page says the product isn't available, without an error, and links back to the list.
4. **Given** a signed-out visitor, **When** they open a product's address, **Then** the page asks them to sign in.

---

### User Story 3 - Customers' access is fixed; staff can read both catalogs (Priority: P1)

Every customer of a shop can read its catalog without anyone assigning roles, and customers still can't use any staff route. Staff who may view products can read the customer catalog too, for example to check what customers see.

**Why this priority**: Without it, no customer can see anything; with too much, customers could see archived products or manage the catalog.

**Independent Test**: As a new customer, read the catalog through the storefront; then call a staff product route and get a refusal.

**Acceptance Scenarios**:

1. **Given** a newly registered customer, **When** they read the catalog, **Then** it works without any role assignment.
2. **Given** a customer, **When** they call any staff product, currency or settings route, **Then** they are refused with 403.
3. **Given** a customer of another shop, **When** they ask for a product of this shop by its id, **Then** the answer is "not found".
4. **Given** a staff user with the right to view products, **When** they call the customer catalog routes, **Then** they get the same answers a customer gets: active products only, without staff fields.
5. **Given** a staff user without the right to view products, **When** they call the customer catalog routes, **Then** they are refused with 403.

---

### Edge Cases

- **Product service down or slow**: the page shows a loading indicator and, on failure, an error with a retry.
- **Session expired**: the storefront's existing session handling applies.
- **A product archived while the customer looks at the list**: opening it shows "isn't available"; the list shows what the catalog returns after each reload.
- **Long names and descriptions**: the list truncates names visually; the product page shows the full text, keeping its line breaks.
- **A refused page token** (for example after the catalog changed): the list restarts from the first page.
- **Navigation**: Products appears in the shop's header for everyone; signed-out visitors land on the sign-in prompt.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Product MUST give every customer a fixed default set of permissions, defined in its code, that includes reading the catalog; no per-customer assignment is involved.
- **FR-002**: Product MUST offer a customer catalog list that returns only active products of the caller's shop, sorted by SKU, each with id, SKU, name, price and currency, paged by cursor (default 25 per page), with an optional total and an optional search on SKU or name.
- **FR-003**: Product MUST offer a customer catalog detail that returns one active product with its description; an archived, unknown or other shop's product MUST answer "not found".
- **FR-004**: The customer catalog MUST NOT expose staff fields: no action flags, no status filter, no timestamps.
- **FR-005**: The customer catalog routes MUST be open to customers through their default permission set and to staff who may view products (`product.products.view`); other staff and the platform admin MUST be refused with 403. The staff product, currency and settings routes MUST stay refused to customers.
- **FR-006**: Every customer catalog route MUST be covered by Product's no-roles route test (a staff user with no roles gets 403) and by a test that a customer gets the catalog; anonymous calls MUST still be refused by the gateway.
- **FR-007**: The storefront MUST have a Products page under `/shop/<tenant>/products` with the paged list, page sizes 10, 25 and 50, previous and next, and the total.
- **FR-008**: Search MUST run only on Enter or the search button.
- **FR-009**: The storefront MUST have a product page under `/shop/<tenant>/products/<id>` with name, SKU, price with currency and description, and a way back to the list.
- **FR-010**: Signed-out visitors MUST see a sign-in prompt on both pages, and no catalog request MUST be sent for them.
- **FR-011**: The shop header MUST link to Products.
- **FR-012**: The pages MUST show prices as the catalog returns them, followed by the currency code, and hold no lists of their own.

### Key Entities

- **Catalog product**: a product as a customer sees it: id, SKU, name, price, currency, and, on its own page, description. Only active products are catalog products.
- **Customer permission set**: the fixed permissions every customer of a shop has in Product; for now, reading the catalog.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A newly registered customer can find a product by name and open its page in under 30 seconds, with no staff action needed first.
- **SC-002**: 0 archived products and 0 products of other shops are visible to customers, through the pages or the routes.
- **SC-003**: Search never sends a request while the customer is typing.
- **SC-004**: Every customer catalog route answers 401 without a session, 200 to a customer and to staff who may view products, and 403 to staff without that right; every staff product route answers 403 to customers. All of this is checked by automated tests.
- **SC-005**: The storefront's unit tests cover every state of both pages (signed out, loading, loaded, empty, not available, error), and the end-to-end test registers a customer who finds a product made in the backoffice and opens it.
- **SC-006**: The existing backoffice, storefront, Product and end-to-end checks still pass.

## Assumptions

- The catalog routes are tenant routes: a customer passes through the customer default permission set, a staff user through `product.products.view`. A staff user with no roles is refused, so the existing no-roles route test covers them unchanged; a customer test is added beside it (owner decision, 2026-12-01: staff can read both catalogs, customers only the customer catalog).
- Search, sorting and paging behave like the staff list from 027 (SKU order, SKU or name prefix search, cursor paging, optional total).
- The storefront pages are lazy-loaded and follow the backoffice pages' paging behaviour, copied per page until the shared pager follow-up.
- No cart, no categories and no images; those come with later features.
- Unit tests run with Vitest in the Node image; the e2e test runs in the throwaway `e2e-test` project.
