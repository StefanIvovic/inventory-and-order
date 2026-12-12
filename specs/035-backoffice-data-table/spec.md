# Feature Specification: Shared backoffice data table

**Feature Branch**: `035-backoffice-data-table/01-spec` (one branch per pull request, `035-backoffice-data-table/NN-step`)

**Created**: 2026-12-12

**Status**: Draft

**Input**: User description: "Build a shared table component with search and paging. The same table, search and paging logic is copied across pages." Owner decisions 2026-12-12: backoffice only for now (the storefront follows once the owner has approved the backoffice design); a full table component, where a page defines its columns, gives it the data and the search, and the component renders it all; every table behaves the same, so tables that lack search, paging or a total today gain them, with the needed service changes in one pull request per service; then one pull request adds the table and the next moves the pages onto it.

## User Scenarios & Testing *(mandatory)*

The users are the backoffice staff and the platform admin. Eight backoffice tables each carry their own copy of the table, search, filter, state and paging logic: Users, Tenants, Products, Currencies, Warehouses, Stock, the staff list on each Access tab, and the stock history dialog. The copies have drifted apart:

- The Access lists have no rows-per-page choice, no range or total, fetch every page again instead of reusing one already seen, and offer no Clear filters.
- Currencies has no search and no paging; its service returns every currency at once.
- Stock history has no search, loads more rows under the table instead of paging, and shows no total.

Every fix or change to paging has to be made eight times.

This feature builds one table that every backoffice table uses, and makes all eight behave the same. A page says which columns it shows, how to load a page of data, and which filters it offers. The table does the rest: search and filters, the table itself, the loading, no-access, error and empty states, and the paging bar. Where a service can't yet give the table what it needs (search, paging or a total), the service gains it.

### User Story 1 - Every table pages the same way (Priority: P1)

A staff member opens Products, picks 50 rows per page, steps to page 3 and back, then opens Warehouses, Currencies, an Access tab and a product's stock history. Each table has the same paging bar: rows per page (10, 25 or 50, 25 by default), the range and total ("51–100 of 1,234 products"), and Previous and Next. Going back to a page already seen shows it at once. The next page is fetched quietly in the background, so Next feels instant.

**Why this priority**: Paging is the logic copied most often and the place where the copies differ most. Bringing it together is the main point of the feature.

**Independent Test**: On each of the eight tables, change rows per page, step forward twice and back once, and check the range and total, the button states, and that no page is fetched twice.

**Acceptance Scenarios**:

1. **Given** any backoffice table, **When** it first loads, **Then** it shows 25 rows per page, the first page, and a range with the total, such as "1–25 of 312 users".
2. **Given** a table on page 1 with more data, **When** the user presses Next, **Then** page 2 shows, Previous becomes enabled, and the range moves on by one page.
3. **Given** a table on page 3, **When** the user presses Previous, **Then** page 2 shows without a new request to the service.
4. **Given** a table showing a page, **When** that page arrives, **Then** the next page is requested in the background without showing the loading bar, and pressing Next uses it.
5. **Given** a table on page 3, **When** the user changes rows per page, **Then** the table goes back to page 1 with the new size and fetches the total again.
6. **Given** the last page, **When** it is shown, **Then** Next is disabled; on the first page Previous is disabled; both are disabled while a page is being fetched.
7. **Given** a page request that the service rejects because the paging position is no longer valid, **When** the response arrives, **Then** the table starts again from page 1 with the same filters, without showing an error.
8. **Given** the user presses Next and then changes a filter before the first response arrives, **When** the older response arrives, **Then** it is ignored and only the newest request's result is shown.

---

### User Story 2 - Search and filters work the same on every table (Priority: P1)

A staff member types part of an email into Users' search box. Nothing happens until they press Enter or the search button; then the table starts again from page 1. They pick a Status and a Role, and the table starts again each time. When nothing matches, the table says so and offers Clear filters, which empties the search and resets every filter. Currencies, the Access lists and stock history work the same way.

**Why this priority**: Search and filters sit next to paging on every table and share the same restart rules; they belong to the same piece of work.

**Independent Test**: On each table, type text and wait: no request is made. Press Enter: the table restarts on page 1. Set filters until nothing matches and press Clear filters: the full table returns.

**Acceptance Scenarios**:

1. **Given** any table, **When** the user types in its search box, **Then** no request is made until they press Enter or the search button.
2. **Given** any table, **When** the user presses Enter or the search button, **Then** the search text is trimmed and the table starts again from page 1.
3. **Given** a table with its own filters (such as Status, Role, Warehouse, Kind or Reason), **When** the user changes one, **Then** the table starts again from page 1 with the new filter.
4. **Given** search or filters that match nothing, **When** the result arrives, **Then** the table shows its own empty message (such as "No users match these filters.") with a Clear filters button.
5. **Given** the empty message, **When** the user presses Clear filters, **Then** the search box is emptied, every filter returns to its default, and the table starts again from page 1.
6. **Given** Currencies, **When** the user searches, **Then** currencies whose code or name starts with the text are shown.
7. **Given** stock history, **When** the user searches or picks a Kind or a Reason, **Then** only entries by a user whose email starts with the text, of that kind and with that reason, are shown.
8. **Given** a filter's options and display names, **When** they are shown, **Then** they come from the services (lookups, roles, warehouses) as they do today; the table holds no lists of its own.

---

### User Story 3 - Loading, no access and errors look the same everywhere (Priority: P2)

A staff member with no Inventory role opens Stock and sees "You don't have access to stock." The network drops while they open Users, and they see "Users could not be loaded." with Try again. While any table loads, a progress bar shows where the rows will be.

**Why this priority**: The states are already similar on most pages; bringing them into one place keeps them that way, but the pages work without it.

**Independent Test**: For each table, make the first request slow, then forbidden, then fail, and check the loading bar, the no-access message, and the error message with Try again.

**Acceptance Scenarios**:

1. **Given** any table, **When** its first page is loading, **Then** an indeterminate progress bar labeled for the table (such as "Loading users") shows in place of the rows.
2. **Given** the service refuses the user access, **When** the response arrives, **Then** the table's no-access message shows and no rows.
3. **Given** the service fails for any other reason, **When** the response arrives, **Then** the table's error message shows with a Try again button that loads the table again.
4. **Given** a page whose filters need option data (such as Users, which needs roles and statuses), **When** that data cannot be loaded, **Then** the same error state shows with Try again, which retries everything.

---

### User Story 4 - Row actions keep working (Priority: P2)

A staff member disables a user, archives a product, receives stock, makes a currency the default, and changes a person's roles on Access. After each change the table shows the updated rows, and the page's own buttons (Add staff user, Create product, and so on) still sit in the page header.

**Why this priority**: The tables exist to act on their rows; the shared table must not lose any action the pages have today.

**Independent Test**: Run every row action and every page-header action on every table and check the table shows the change afterwards.

**Acceptance Scenarios**:

1. **Given** a page's columns, **When** the table is shown, **Then** each column shows its header and either a plain value or the page's own cell content (such as a formatted date, a price with its currency, or role display names).
2. **Given** a page's actions column, **When** a row is shown, **Then** only the actions the service allows for that row appear (as today, from each row's action flags).
3. **Given** a row action that changes data, **When** it succeeds, **Then** the table loads again so the change shows. Tables that start again from page 1 after a change today still do so, and the Access lists still reload the page the user is on.
4. **Given** an action in the page header (such as Add staff user), **When** it succeeds, **Then** the page can tell the table to start again from page 1.

---

### User Story 5 - The same table inside a dialog (Priority: P3)

A staff member opens a product's stock history from the Stock page. The dialog shows the same search, Kind and Reason filters, table and paging bar as the pages, sized to fit the dialog, instead of a Load more button.

**Why this priority**: Only one dialog has a table today, but leaving it out would keep a separate copy of the logic.

**Independent Test**: Open stock history for a product with more than 25 entries; search, filter by kind, page forward and back, and close the dialog.

**Acceptance Scenarios**:

1. **Given** the stock history dialog, **When** it opens, **Then** it shows the first 25 entries, newest first, with the range and total, and no Load more button.
2. **Given** the stock history dialog, **When** the user pages, searches or filters, **Then** it behaves as every other table does.

---

### Edge Cases

- A page holds fewer rows than the page size: the range shows the real count ("26–31 of 31 users"), and Next is disabled.
- A row is removed while the user is on the last page and that page becomes empty: the table shows the empty state, and Previous still works.
- The background request for the next page fails: nothing is shown, and pressing Next fetches the page normally.
- The total is very large: it is shown with thousands separators ("1–25 of 2,000,000 users").
- The user presses Next many times quickly: each press waits until the previous page has arrived (Next is disabled while fetching).
- A page that is not available to the signed-in user (for example the platform admin on a shop page) keeps its own "This page isn't available to you." message; the table is not shown at all.
- On the Access page, the search text carries over between service tabs as it does today, and each tab has its own table with its own paging.
- A person added a moment ago may not appear yet on Access; the Access empty message keeps saying so.
- The product form's currency choice: once Currencies is paged, the form can still pick any of the shop's currencies, however many there are.

## Requirements *(mandatory)*

### Functional Requirements

**Shared table**

- **FR-001**: The backoffice MUST have one shared table that renders search and filters, the table, the states and the paging bar, using the card layout, spacing and controls set by feature 033 on pages, and fitting the same parts inside a dialog.
- **FR-002**: A page MUST be able to define the table's columns: for each column a header and either a plain value or the page's own cell content, plus an optional actions column whose content is supplied by the page.
- **FR-003**: A page MUST be able to give the table a way to load one page of data, given the current search and filters, the page size, the paging position, and whether to include the total.
- **FR-004**: A page MUST be able to give the table its search box label and its own filter fields, which the table places beside the search box.
- **FR-005**: Search MUST run only when the user presses Enter or the search button, never while typing, and MUST trim the text.
- **FR-006**: Changing search, any filter or the page size MUST start the table again from page 1 and ask for the total again.
- **FR-007**: The paging bar MUST offer 10, 25 and 50 rows per page, start at 25, show the range of rows on screen with the total, and offer Previous and Next.
- **FR-008**: Pages already seen in the current search MUST be shown again without a new request, and the next page MUST be fetched in the background without the loading bar.
- **FR-009**: Only the response to the newest request MUST be shown; older responses MUST be ignored.
- **FR-010**: A response saying the paging position is no longer valid MUST start the table again from page 1 without an error.
- **FR-011**: The table MUST show a loading bar, a no-access message, an error message with Try again, and an empty message with Clear filters, with the messages and labels supplied by the page.
- **FR-012**: A page MUST be able to tell the table to load again from page 1, or to load the current page again, after an action.
- **FR-013**: The table MUST hold no fixed lists of options or names; filter options and display names keep coming from the services.

**Pages**

- **FR-014**: Users, Tenants, Products, Currencies, Warehouses, Stock, the Access staff lists and the stock history dialog MUST use the shared table, and their own copies of the table, search, state and paging logic MUST be removed.
- **FR-015**: Currencies MUST gain search (code or name, starting with the text) and paging; the product form MUST still be able to pick any of the shop's currencies, searching for them when there are many, and MUST still start on the shop's default currency.
- **FR-016**: Stock history MUST gain search (the email of the user who made the entry, starting with the text), Kind and Reason filters whose options come from the existing entry-kind and adjustment-reason lookups, and the paging bar in place of Load more, newest entries first.
- **FR-017**: The Users and Stock pages MUST look the same as in the design-system screenshot checks, so those checks pass without new reference pictures.
- **FR-018**: All existing backoffice behavior covered by unit and end-to-end tests MUST keep working; tests that check a page's own copy of paging MUST move to the shared table's tests.

**Services**

- **FR-019**: The staff lists behind the Access tabs in Identity, Product and Inventory MUST report a total when asked, as the other lists already do.
- **FR-020**: Product's currency list MUST accept search, a page size of 1 to 100, a paging position and a request for the total, and MUST reject an invalid paging position the same way the other lists do.
- **FR-021**: Inventory's stock history list MUST accept search, a kind filter and a reason filter, and MUST report a total when asked.
- **FR-022**: Each service's changes MUST keep its existing callers working, MUST keep each list's page size limit (no list returns everything at once), and MUST be covered by that service's own tests.

### Key Entities

- **Column**: what one table column shows: a key, a header, and either a value from the row or the page's own cell content.
- **Page of data**: the rows the service returned for one request, the position of the next page if there is one, the total when it was asked for, and the list-wide actions the service allows.
- **Table view**: the current search, filters, page size, page number, pages already seen, and state (loading, no access, error, empty, showing rows).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: All eight backoffice tables use the one shared table, and none of them keeps its own paging, search or state logic.
- **SC-002**: Every backoffice table offers search, rows per page, and a range with the total.
- **SC-003**: The eight table files together have under half the lines they have today (2,527 lines on master).
- **SC-004**: The design-system screenshot checks for Users and Stock pass with the current reference pictures.
- **SC-005**: Every existing backoffice unit and end-to-end test passes, with paging tests moved to the shared table, and every service's test suite passes with the new list options covered.
- **SC-006**: On every table, going back to a page already seen and pressing Next after the background fetch show the page without waiting on the network.
- **SC-007**: A change to paging, search or the table states is made in one place and shows on all eight tables.

## Assumptions

- The shared table is for the backoffice only. The storefront catalog keeps its own list until the owner approves the backoffice design and a storefront feature starts.
- Each page keeps its current wording for titles, labels and messages, and its page-header actions.
- The check that a page is available to the signed-in user (for example, shop pages are not for the platform admin) stays on each page, outside the table.
- The Access page and the stock history dialog have no screenshot checks, so no reference picture changes; the 033 screenshot of the Access roles dialog is not a table and is unaffected.
- Totals use the same counting the other lists use today; the open question of slow totals on very large staff lists (2 million rows) stays a separate follow-up.
- Delivery (owner decisions 2026-12-12): the spec PR; one PR per service for its list changes (Identity, Product, Inventory); one PR that adds the shared table with its tests; one PR that moves all eight tables onto it and removes their copies. Service changes merge before the pages that use them.
