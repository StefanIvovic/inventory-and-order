# Feature Specification: Product Catalog API

**Feature Branch**: `027-product-catalog-api`

**Created**: 2026-11-30

**Status**: Draft

**Input**: User description: "027 product-catalog-api: the Product service's catalog API and its first integration events, per the owner decisions in project memory (product-service-plan): core fields SKU, name, description, price and a status lookup; one currency per tenant as a Product-owned ISO code setting (changed by the owner on 2026-11-30 to a currency per product from the tenant's own list, see Assumptions); SKU required, never changes, unique per tenant ignoring case. Proposal accepted by the owner on 2026-11-30: currency setting GET/PUT /settings/currency, admin only, changeable only while the tenant has no products, product creation refused until it is set; GET /products with keyset paging and SKU-or-name prefix search, GET /products/{id}, POST /products, PUT /products/{id} (name, description, price; SKU fixed), POST /products/{id}/archive and /restore, with canCreate/canEdit/canArchive flags; permissions product.products.view, product.products.manage and product.settings.manage, administrator all, viewer view; events in Product.Contracts 0.1.0 (product-created, product-updated, product-archived, carrying SKU, name, price and currency) published to product.events, declared in the topology file. No UI (backoffice Products page is 028, storefront 029)."

## User Scenarios & Testing *(mandatory)*

The users are a tenant's staff. Today Product only knows users and roles. This feature lets a tenant manage its currencies and keep a catalog of products, each priced in one of them, and tells other services (Inventory and Order, later) about every change.

### User Story 1 - Manage the tenant's currencies (Priority: P1)

Every tenant has its own list of currencies, starting with EUR and USD, and a default currency, EUR to begin with. A tenant administrator adds currencies the tenant sells in, removes unused ones, and changes the default.

**Why this priority**: Every price is in one of the tenant's currencies, so the list must exist before products.

**Independent Test**: In a new tenant, list currencies: EUR and USD, default EUR. Add CHF, make it the default, remove USD. Try to remove a currency a product uses: refused.

**Acceptance Scenarios**:

1. **Given** a newly created tenant, **When** its currencies are listed, **Then** they are EUR and USD with their names and decimals, and EUR is the default.
2. **Given** a tenant, **When** an admin adds a currency with an ISO-format code, a name and its number of decimals (0–4), **Then** it is in the tenant's list; adding a code the tenant already has is a conflict.
3. **Given** a currency no product uses and that is not the default, **When** the admin removes it, **Then** it is gone; one used by a product, or the default, is refused with a clear error.
4. **Given** a currency in the tenant's list, **When** the admin makes it the default, **Then** new products use it unless they name another; existing products are unchanged.
5. **Given** a caller without `product.settings.manage`, **When** they add, remove or change the default, **Then** the answer is 403; reading the list and the default needs `product.products.view`.
6. **Given** another tenant's currencies, **When** a tenant lists its own, **Then** it never sees them.
7. **Given** the currency list, **When** it is returned, **Then** it carries `canAdd` for the screen and `canRemove` and `canSetDefault` per currency, combining permission with whether the currency is the default or in use.

---
### User Story 2 - Create and browse products (Priority: P1)

Staff with the right to manage products create a product with its SKU, name, description and price. Staff who can view products page through the catalog and search it.

**Why this priority**: It is the catalog itself; everything after it (backoffice page, storefront, Inventory, Order) needs it.

**Independent Test**: Create two products, list them sorted by SKU with paging, search by SKU or name prefix, and open one.

**Acceptance Scenarios**:

1. **Given** a tenant, **When** a manager creates a product with SKU, name, description, price and optionally a currency from the tenant's list, **Then** it is created as active, priced in that currency or in the tenant's default when none is given, and the answer gives its id. A currency not in the tenant's list is a validation error.
2. **Given** an existing SKU in the tenant, **When** a product is created with the same SKU in any letter case, **Then** it is refused as a conflict. Another tenant may use the same SKU.
3. **Given** missing or invalid fields (empty SKU or name, SKU or name too long, negative price, more decimals than the currency allows), **When** a product is created, **Then** it is a validation error listing each field.
4. **Given** a catalog, **When** a viewer lists products, **Then** they get a page in SKU order with a way to ask for the next page, the page size options 10, 25 and 50 (default 25), and the total count.
5. **Given** a search text, **When** products are listed, **Then** only products whose SKU or name starts with it, ignoring case, are returned.
6. **Given** a status filter (active, archived, or all; default active), **When** products are listed, **Then** only those products are returned.
7. **Given** a product id of another tenant, **When** it is opened, **Then** the answer is 404.
8. **Given** a caller without `product.products.view`, **When** they list or open products, **Then** the answer is 403.

---

### User Story 3 - Edit, archive and restore products (Priority: P2)

A manager changes a product's name, description and price, archives a product that is no longer sold, and restores it later. The SKU never changes.

**Why this priority**: Catalogs change; archiving instead of deleting keeps history that orders will refer to.

**Independent Test**: Edit a product, archive it (it disappears from the default list), restore it.

**Acceptance Scenarios**:

1. **Given** a product, **When** a manager edits its name, description, price or currency (from the tenant's list), **Then** the changes are saved and the SKU is unchanged; a request that tries to change the SKU is refused.
2. **Given** an active product, **When** a manager archives it, **Then** its status is archived; archiving it again changes nothing.
3. **Given** an archived product, **When** a manager restores it, **Then** it is active again; restoring an active product changes nothing.
4. **Given** an archived product, **When** a manager tries to edit it, **Then** it is refused; it must be restored first.
5. **Given** a list or a single product, **When** it is returned, **Then** it carries `canEdit`, `canArchive` and `canRestore` per product and `canCreate` for the screen, combining the caller's permissions with the product's status.

---

### User Story 4 - Other services hear about catalog changes (Priority: P2)

Every created, changed, archived or restored product is announced to other services, with its SKU, name, price and currency, so Inventory and Order can keep their own copies later.

**Why this priority**: The constitution has services keep local read models from events (Order keeps product prices); the events must exist before those services do.

**Independent Test**: Bind a queue to Product's exchange; create, edit, archive and restore a product; four messages arrive with the right routing keys and content.

**Acceptance Scenarios**:

1. **Given** a product is created, edited, archived or restored, **When** the change is saved, **Then** exactly one matching event is published after the commit, with the product id, tenant, SKU, name, price, currency and status.
2. **Given** a change that is refused or a no-op (archiving an archived product), **When** it is handled, **Then** no event is published.
3. **Given** Product's events, **When** the topology is checked, **Then** Product's own exchange exists before any service starts, and the contracts package carries explicit, versioned identities for each event.

---

### Edge Cases

- **Two products created at once with the same SKU**: exactly one succeeds; the other is a conflict.
- **SKU format**: letters, digits, `-`, `_` and `.`, 1 to 64 characters, no spaces; stored as entered and compared ignoring case.
- **Currency decimals**: a price may not have more decimals than its currency allows (two for EUR, none for a currency added with 0).
- **Price zero**: allowed (free items); negative is not.
- **Archived products and currencies**: an archived product still uses its currency, so that currency cannot be removed.
- **Changing the default currency**: only affects products created afterwards.
- **Currency code format**: three upper-case letters (ISO 4217 style); the name is required (1–100 characters); decimals 0–4. A currency's decimals never change once added.
- **Paging while the catalog changes**: paging is by SKU keyset, so no product is skipped or repeated when others are added.
- **No UI**: the backoffice Products page is 028, the storefront catalog 029.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Each tenant MUST have its own list of currencies (ISO-format code, name, decimals 0–4), readable with `product.products.view`; a tenant admin with `product.settings.manage` MUST be able to add currencies and remove unused ones.
- **FR-002**: A global list of default currencies MUST be created by a database migration in every environment, holding EUR (Euro, 2 decimals) and USD (United States dollar, 2 decimals). Every tenant MUST get a copy of the defaults and the default currency EUR when Product learns of it, and tenants Product already knows MUST get them in the same migration.
- **FR-003**: Each tenant MUST have a default currency from its own list, changeable with `product.settings.manage`. A currency that is the default or used by any product (active or archived) MUST NOT be removable, enforced by the database.- **FR-004**: A product MUST have an id, SKU, name, optional description, price (an amount), currency (one of the tenant's currencies) and status (active or archived, from Product's status lookup), and belong to one tenant.
- **FR-005**: The SKU MUST be required, MUST follow the format in Edge Cases, MUST NOT change after creation, and MUST be unique within the tenant ignoring case, enforced by the database.
- **FR-006**: Name MUST be required (1–200 characters); description is optional (up to 2000 characters); price MUST be zero or more with no more decimals than the product's currency allows.
- **FR-007**: `GET /products` MUST page by SKU with keyset paging (the backoffice offers page sizes 10, 25 and 50, default 25; the API accepts 1–100), return the total, filter by status (active by default), and search by SKU or name prefix ignoring case.
- **FR-008**: `GET /products/{id}`, `POST /products`, `PUT /products/{id}`, `POST /products/{id}/archive` and `POST /products/{id}/restore` MUST behave as the acceptance scenarios state; another tenant's product is 404.
- **FR-009**: Responses MUST carry `canCreate` at screen level and `canEdit`, `canArchive` and `canRestore` at item level, combining permission and status.
- **FR-010**: Permissions `product.products.view`, `product.products.manage` and `product.settings.manage` MUST exist with display names; the administrator role holds all Product permissions and the viewer role holds `product.roles.view` and `product.products.view`.
- **FR-011**: Product MUST publish `product-created`, `product-updated`, `product-archived` and `product-restored` events, each with an explicit versioned identity in `Product.Contracts`, to Product's own exchange, only after the change commits, and never for a refused or no-op request.
- **FR-012**: The topology file MUST declare Product's events exchange; `Product.Contracts` 0.1.0 MUST be releasable by tag for later consumers.
- **FR-013**: The product status list MUST come from Product's lookup tables, seeded on start, and be readable through Product's lookups route, as Identity's are. Currencies are tenant data, not a lookup.
- **FR-014**: The no-roles route test MUST cover every new route.

### Key Entities

- **Default currency**: global template rows (EUR, USD) created by migration.
- **Tenant currency**: a currency in one tenant's list: code, name, decimals.
- **Tenant settings**: the tenant's default currency.
- **Product**: id, tenant, SKU, name, description, price amount, currency, status.
- **Product event**: product id, tenant, SKU, name, description, price, currency, status.
- **Lookups**: `product-status` (active, archived).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In a new tenant, a manager can create a first product in one request, priced in EUR without choosing anything.
- **SC-002**: Listing a page of 25 products, with or without a search, stays fast in a tenant with 100,000 products (checked with a query plan test, as for staff and tenants).
- **SC-003**: 100% of duplicate SKUs in a tenant are refused, including concurrent creates and different letter case.
- **SC-004**: Every successful create, edit, archive or restore publishes exactly one event, and refused or no-op requests publish none.
- **SC-005**: 100% of new routes answer 403 to a signed-in user with no Product roles.
- **SC-006**: The existing Identity, Product, gateway and end-to-end checks still pass.

## Assumptions

- Owner decision 2026-11-30: a currency per product from the tenant's own list, default EUR, replacing the earlier "one currency per tenant". Currency codes are not checked against the official ISO list; the tenant enters code, name and decimals.
- No product images, categories or stock; stock belongs to Inventory.
- Prices are tax-agnostic amounts; taxes are out of scope.
- The backoffice page (028) and the storefront (029) consume these routes; the API shapes follow the existing backoffice paging pattern.
- Events carry the full current state so consumers need no call back to Product.
- `Product.Contracts` 0.1.0 is tagged after merge, with the owner's approval.
