# Feature Specification: Backoffice Products and Currencies Pages

**Feature Branch**: `028-backoffice-products`

**Created**: 2026-11-30

**Status**: Draft

**Input**: User description: "028 backoffice-products: the backoffice pages for 027's catalog API, accepted by the owner on 2026-11-30. A Products page: list with SKU, name, price with currency and status; page sizes 10/25/50 (default 25) with a total; search on Enter or a button only; an active/archived/all filter; all options and labels from the API. A create/edit dialog: SKU (fixed after creation), name, description, price, and a currency picker from /currencies with the tenant's default preselected; archive and restore per row; every action shown only when the API's flags allow it. A Currencies page: the tenant's list, add, remove and set default, gated by the API's flags. Navigation entries Products and Currencies. Vitest unit tests in the Node image and an e2e spec in the throwaway e2e project."

## User Scenarios & Testing *(mandatory)*

The users are a tenant's staff in the backoffice. Today they can only see users and roles there. The catalog API from 027 exists, but nobody can use it without calling the API by hand. This feature gives them pages for it.

### User Story 1 - Browse and find products (Priority: P1)

A staff member with the right to view products opens Products, sees the catalog in pages, searches it, and filters by status.

**Why this priority**: Everything else on the page builds on seeing the catalog.

**Independent Test**: Sign in as the demo admin, open Products, page through, search for a SKU, switch the filter to archived.

**Acceptance Scenarios**:

1. **Given** a catalog, **When** the page opens, **Then** it lists active products sorted by SKU, with SKU, name, price with its currency, and status, 25 per page with a total, and a way to choose 10, 25 or 50 and move to the next and previous pages.
2. **Given** a search text, **When** the user presses Enter or the search button, **Then** only matching products are shown; typing alone never searches.
3. **Given** the status filter, **When** the user picks active, archived or all, **Then** the list shows those products, from the first page.
4. **Given** a user without `product.products.view`, **When** they open Products, **Then** the page says they have no access, without an error.
5. **Given** status names, **When** they are shown, **Then** they come from the API's status list, never from codes written in the page.

---

### User Story 2 - Create and edit products (Priority: P1)

A staff member with the right to manage products creates a product, choosing its currency from the tenant's list (the default is preselected), and edits it later. The SKU can be entered only when creating.

**Why this priority**: Without it, the catalog can't be filled from the backoffice.

**Independent Test**: Create a product priced in USD, find it in the list, edit its price, and see the SKU field locked while editing.

**Acceptance Scenarios**:

1. **Given** a manager, **When** they open the create dialog, **Then** it offers SKU, name, description, price and currency, with the tenant's default currency preselected and the list from the API.
2. **Given** valid input, **When** they save, **Then** the product is created, the dialog closes, the list reloads and shows it, and a short confirmation is announced.
3. **Given** invalid input or a conflict (a field error, a duplicate SKU, a currency removed meanwhile), **When** they save, **Then** the dialog stays open and shows the API's message next to the field or at the top.
4. **Given** an existing product, **When** a manager edits it, **Then** the SKU is shown but can't be changed, and the other fields are prefilled.
5. **Given** a viewer, **When** they look at the page, **Then** there is no create button and no edit action.

---

### User Story 3 - Archive and restore products (Priority: P2)

A manager archives a product that is no longer sold and restores it later, from its row.

**Why this priority**: Archiving keeps the catalog tidy; the API already supports it.

**Independent Test**: Archive a product (it leaves the active list), switch to archived, restore it.

**Acceptance Scenarios**:

1. **Given** an active product the API says can be archived, **When** the manager chooses Archive and confirms, **Then** it is archived and the list reloads.
2. **Given** an archived product, **When** the manager chooses Restore, **Then** it is active again and the list reloads.
3. **Given** a row whose flags don't allow an action, **When** it is shown, **Then** that action isn't offered.

---

### User Story 4 - Manage the tenant's currencies (Priority: P2)

A manager opens Currencies, sees the tenant's currencies and the default, adds a currency, makes one the default, and removes an unused one.

**Why this priority**: Prices can only use the tenant's currencies, so the list must be manageable from the backoffice.

**Independent Test**: Add CHF, make it the default, remove USD, try to remove the default (not offered).

**Acceptance Scenarios**:

1. **Given** the page, **When** it opens, **Then** it lists each currency with code, name, decimals and whether it is the default.
2. **Given** a manager, **When** they add a currency with code, name and decimals, **Then** it appears in the list; API errors (bad code, already there) are shown in the dialog.
3. **Given** a currency the API says can become the default, **When** the manager chooses Make default, **Then** it becomes the default.
4. **Given** a currency the API says can be removed, **When** the manager chooses Remove and confirms, **Then** it disappears; for the default or a used currency the action isn't offered, and a refusal from the API (a race) is shown.
5. **Given** a viewer, **When** they open Currencies, **Then** they see the list with no actions.

---

### Edge Cases

- **Product service down or slow**: the page shows the shared loading indicator and, on failure, an error with a retry, as the other pages do.
- **Session expired**: the shared session handling applies.
- **A product changed by someone else**: the list shows what the API returns after each reload; no live updates.
- **Long names and descriptions**: the list truncates visually; the dialog shows the full text.
- **Price input**: the field accepts a decimal number; the API decides the allowed decimals and its message is shown.
- **Navigation**: Products and Currencies appear for tenant staff like Users and Roles; the pages themselves show "no access" when the API answers 403. The platform admin doesn't see them.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The backoffice MUST have a Products page listing the tenant's products from `GET /api/product/products`, with SKU, name, price with currency, and status; status names from the API's `product-status` list.
- **FR-002**: The list MUST page by the API's cursor with page sizes 10, 25 and 50 (default 25), show the total, and offer previous and next.
- **FR-003**: Search MUST run only on Enter or the search button; the status filter offers active (default), archived and all.
- **FR-004**: A create dialog and an edit dialog MUST send the API's fields; the currency picker MUST list the tenant's currencies from `GET /api/product/currencies` with the default preselected; the SKU MUST be read-only when editing.
- **FR-005**: Archive and restore MUST be offered per row exactly when the API's flags allow, with a confirmation for archive.
- **FR-006**: The create button and each row action MUST be shown only when the API's flags (`canCreate`, `canEdit`, `canArchive`, `canRestore`) allow.
- **FR-007**: The backoffice MUST have a Currencies page listing the tenant's currencies with add, remove (confirmed) and make-default actions gated by the API's flags (`canAdd`, `canRemove`, `canSetDefault`).
- **FR-008**: API errors MUST be shown with the API's message: field errors next to their fields, other errors at the top of the dialog or page.
- **FR-009**: A 403 MUST show a "no access" state, not an error.
- **FR-010**: Navigation MUST offer Products and Currencies to tenant staff, not to the platform admin.
- **FR-011**: Every request MUST go through the gateway with the existing session and the shared loading indicator; background requests (such as lookups) don't show it.
- **FR-012**: The pages MUST hold no lists of their own: currencies, statuses and labels come from the API.

### Key Entities

- **Product row**: SKU, name, price, currency, status, and its action flags.
- **Currency row**: code, name, decimals, whether it is the default, and its action flags.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A manager can create a product from the backoffice in under a minute, without leaving the Products page.
- **SC-002**: 100% of actions shown in the UI are allowed by the API's flags; none is shown that the API would refuse for permission or status reasons.
- **SC-003**: Search never sends a request while the user is typing.
- **SC-004**: The unit tests cover every state of both pages (loading, loaded, no access, error, and empty for Products), and the end-to-end test creates, finds, edits and archives a product through the UI.
- **SC-005**: The existing backoffice, storefront and end-to-end checks still pass, and the initial bundle stays within the backoffice's budget.

## Assumptions

- The 027 API shapes are final for this feature; no API change is needed.
- Assigning Product roles in the UI is a later feature; the Roles page still shows Identity's roles.
- Pages are lazy-loaded like the existing ones, so the initial bundle grows little.
- The paging code is copied per page, as decided for the Tenants page (023), until the shared pager follow-up.
- Unit tests run with Vitest in the Node image; the e2e test runs in the throwaway `e2e-test` project.
