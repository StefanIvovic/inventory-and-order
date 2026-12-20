# Feature Specification: Storefront design system, the same as the backoffice

**Feature Branch**: `037-storefront-design-system/01-spec` (one branch per pull request, `037-storefront-design-system/NN-step`)

**Created**: 2026-12-19

**Status**: Draft

**Input**: User description: "Storefront design system, the same as the backoffice's (feature 033) and its shared data table (feature 035)." Owner decisions 2026-12-19: the owner approved the backoffice design, the condition set in 033 and 035 for starting the storefront, and said the storefront "should be the same".

## User Scenarios & Testing *(mandatory)*

The users are a shop's customers: visitors who have not signed in yet, and signed-in customers who browse the shop's products. Today the storefront looks the way the backoffice did before 033:

- It uses fixed azure colors and the computer's system font, has no icon set (the search icon is drawn by hand), and offers light mode only.
- The top bar shows the shop's address name (`demo`), not the shop's name.
- There are no breadcrumbs, title row, footer or cards. Home says only "Welcome to demo.", and the product page is a few lines of text.
- The catalog carries its own copy of the table, search, states and paging that the backoffice replaced with its shared table in 035.

This feature gives the storefront the backoffice's approved design: the same Material controls, typeface and icons, the same frame (top bar, breadcrumbs, title row, footer), data on cards, the same theme menu, and the same table behavior in the catalog.

### User Story 1 - Controls look and behave like the backoffice (Priority: P1)

A customer opens Products. The search box is an outlined Material field with a floating label and a Material search icon. Buttons, menus and the rows-per-page dropdown use the same typeface, shapes and states as the backoffice.

**Why this priority**: It is the base every other story builds on, and the main visible difference from the approved backoffice.

**Independent Test**: Open every storefront page. Each text field, dropdown and search box is outlined, with no filled background, all text uses the Material typeface, and every icon comes from the Material icon set.

**Acceptance Scenarios**:

1. **Given** any page with a text field, dropdown or search box, **When** it is shown, **Then** the field is outlined with a floating label and no filled background, in its empty, focused, filled, disabled and error states.
2. **Given** any page, **When** it is shown, **Then** all text uses the same typeface and type scale as the backoffice, not the computer's system font.
3. **Given** an action such as search, sign in, sign out, account or back, **When** it is shown, **Then** it carries the matching Material icon; buttons that show only an icon have an accessible name and a tooltip.
4. **Given** a page's main action and its secondary actions, **When** they are shown, **Then** the main action is a filled button and secondary actions are text or outlined buttons, as in the backoffice.
5. **Given** a slow or offline network for outside sites, **When** the storefront loads, **Then** the typeface and icons still show, because the storefront serves them itself.

---

### User Story 2 - Always know which shop I am in and where (Priority: P1)

A customer of Demo Shop signs in. The top bar says "Demo Shop". On a product's page the breadcrumbs read Home › Products › Blue mug, the page title "Blue mug" sits in a title row, and a footer at the bottom shows the shop's name, the app version and the copyright.

**Why this priority**: Customers of different shops use the same storefront; the shop's name is what tells them they are in the right one. The frame is also where the theme menu lives.

**Independent Test**: Sign in as customers of two shops in turn and open the same page: the top bar names each shop. Open Home, Products, a product and Account: each shows breadcrumbs that end with the page, a title row and the footer.

**Acceptance Scenarios**:

1. **Given** a signed-in customer, **When** any page is shown, **Then** the top bar shows their shop's name.
2. **Given** a visitor who has not signed in, **When** any page is shown, **Then** the top bar shows the shop's address name (`demo`), and the shop's real name once they sign in.
3. **Given** the top bar, **When** it is shown, **Then** it holds the Products link, the theme menu, and either the account menu (Account, Sign out) or a Sign in button.
4. **Given** any page, **When** it is shown, **Then** breadcrumbs start at Home and end with the page's name (the product's name on a product page, Home alone on Home); earlier crumbs are links and the last one is not.
5. **Given** any page, **When** it is shown, **Then** a title row shows the page name and, at its end, the page's main action when there is one.
6. **Given** any page, **When** it is shown, **Then** a footer shows the shop's name, the app version, and a copyright line with the current year.
7. **Given** a phone-width screen, **When** a page is shown, **Then** the top bar's links move behind a menu button, the shop name is shortened with the full name on hover or long press, and the breadcrumbs show at least the current page.

---

### User Story 3 - The catalog behaves like every backoffice table (Priority: P1)

A customer opens Products, searches for "mug", picks 50 rows per page, steps forward and back. The search and the product table each sit on a card. The paging bar shows the rows per page (10, 25 or 50, 25 by default), the range and total ("1–25 of 312 products"), and Previous and Next. Going back to a page already seen shows it at once, and Next feels instant because the next page was fetched in the background.

**Why this priority**: The owner wants the storefront to behave like the approved backoffice, and the catalog is the only list customers use.

**Independent Test**: In the catalog, type text and wait: no request is made. Press Enter: the table starts again from page 1. Change rows per page, step forward twice and back once, and check the range and total, the button states, and that no page is fetched twice. Search for something that matches nothing and press Clear filters.

**Acceptance Scenarios**:

1. **Given** the catalog, **When** it is shown, **Then** the search sits on one card and the product table with its paging bar on another, as on backoffice list pages.
2. **Given** the catalog, **When** the customer types in the search box, **Then** no request is made until they press Enter or the search button; the text is trimmed and the table starts again from page 1.
3. **Given** the catalog, **When** a page is shown, **Then** paging, the range with the total, pages already seen, the background fetch of the next page, ignoring older responses, and restarting from page 1 when the paging position is no longer valid all behave exactly as in the backoffice tables.
4. **Given** a search that matches nothing, **When** the result arrives, **Then** the table shows "No products match this search." with Clear filters, which empties the search and starts again from page 1, as in the backoffice.
5. **Given** a shop with no products on sale, **When** the catalog is shown, **Then** the table shows "No products yet." inside its card.
6. **Given** the catalog is loading, refused or failing, **When** it is shown, **Then** the loading bar, the no-access message and the error message with Try again appear inside the table's card, as in the backoffice.
7. **Given** a product's row, **When** the customer picks its name, **Then** the product's page opens.

---

### User Story 4 - Pages bring out what the customer is looking at (Priority: P2)

A visitor opens the shop: Home shows a welcome card with Sign in. After signing in, Home shows a card for each area (Products, Your account), each with its icon, name, a short description and a link. A product's page shows the product on a card: name, price with currency, SKU and description. Account shows the email and shop on a card.

**Why this priority**: It makes the pages readable and consistent with the backoffice, but the pages work without it.

**Independent Test**: Open Home as a visitor and as a customer, a product page and Account: each page's content sits on cards on the page background, with the same spacing as the backoffice.

**Acceptance Scenarios**:

1. **Given** a visitor, **When** Home is shown, **Then** it shows a welcome card naming the shop with a Sign in button.
2. **Given** a signed-in customer, **When** Home is shown, **Then** it shows a card for each area they may open, each with its icon, name, short description and link.
3. **Given** a product page, **When** it is shown, **Then** the product's name is the page title, and its price with currency, SKU and description sit on a card; "This product isn't available." and the error with Try again appear inside that card.
4. **Given** Account, **When** it is shown, **Then** the customer's email and shop sit on a card.
5. **Given** a page that needs sign-in and a visitor, **When** it is shown, **Then** the sign-in prompt sits on a card with a filled Sign in button.
6. **Given** any page, **When** it is shown, **Then** spacing between cards, inside cards and between controls follows the backoffice's spacing scale and content width.

---

### User Story 5 - Light, dark and my own color (Priority: P3)

A customer browsing at night opens the theme menu in the top bar and picks Dark, then a green color. Every page, menu and message turns dark and green. The next day, in the same browser, the storefront opens dark and green.

**Why this priority**: The owner wants the storefront to be the same as the backoffice, which has it, but it matters only once the look is consistent.

**Independent Test**: Pick Dark and a color, reload, sign out and in again: both stay. Open the storefront in another browser: it uses the defaults.

**Acceptance Scenarios**:

1. **Given** the theme menu, **When** the customer opens it, **Then** they can choose Light, Dark or System, and one of the same preset colors as the backoffice, each shown as a swatch with its name.
2. **Given** System is chosen, **When** the computer switches between light and dark, **Then** the storefront follows without a reload.
3. **Given** a choice is made, **When** the customer reloads, signs out and in, or opens a new tab in the same browser, **Then** the choice is kept, and the page opens in the chosen theme without first flashing the other one.
4. **Given** a browser that has never chosen, **When** the storefront opens, **Then** it uses System and the default color.
5. **Given** any theme and color, **When** any page, menu, table or message is shown, **Then** text and controls keep at least the contrast WCAG 2.1 AA requires.
6. **Given** the "shop doesn't exist" screen and the "having trouble" and "sign-in unavailable" messages, **When** they are shown, **Then** they use the chosen theme too.

---

### User Story 6 - The look cannot drift silently (Priority: P3)

A developer changes a storefront page. The automated checks look at the key storefront pages in every mode and color and fail when the controls, frame, cards or contrast drift from the design. Owner decision 2026-12-19: no screenshot pictures are committed unless the owner asks, so these checks use no pictures.

**Why this priority**: It keeps the storefront and the backoffice from drifting apart again.

**Independent Test**: Change the catalog's search field back to the filled style: the check fails and names the field.

**Acceptance Scenarios**:

1. **Given** the key pages (Home as a visitor, Home signed in, Products, a product page, Account), **When** the end-to-end checks run, **Then** each is checked for the frame, the shop's name, cards, outlined fields, the typeface and icon font, and contrast in every mode and color.
2. **Given** a change that breaks one of these, **When** the checks run, **Then** they fail and name what changed.

### Edge Cases

- The browser cannot save the theme (storage blocked or private mode): the storefront uses the defaults and works normally, without an error.
- A saved color no longer exists in the preset list: the default color is used.
- The theme chosen in the backoffice does not carry over to the storefront, or the other way round; each app keeps its own choice.
- A signed-in customer's shop name cannot be loaded: the top bar shows the shop's address name, and the page still works.
- A very long shop name or product name: it is shortened with an ellipsis in the top bar, breadcrumbs and table, and the full name shows on hover; the product page title wraps instead.
- An address inside a shop that matches no page shows Home, with Home as the only crumb.
- A product page opened directly from a link: the breadcrumbs still read Home › Products › {product name}, and the Products crumb opens the catalog's first page.
- Menus, tooltips and the loading bar follow the chosen theme, including when opened while the theme changes.
- Keyboard users can reach the theme menu, the breadcrumbs and the top bar links, and see a visible focus on each.

## Requirements *(mandatory)*

### Functional Requirements

**Same design as the backoffice**

- **FR-001**: The storefront MUST use the backoffice's approved design: the same Material controls in the outlined style, typeface and type scale, icon set, button roles, card surfaces, spacing scale and content width.
- **FR-002**: The storefront MUST serve its typeface and icon set itself; loading a page MUST NOT make requests to outside services.
- **FR-003**: No storefront page may restyle Material components with its own colors, fonts or shapes, and the hand-drawn icons MUST be replaced by the icon set.
- **FR-004**: Where the storefront and the backoffice show the same kind of element (theme menu, breadcrumbs, title row, footer, cards, the table with its search, states and paging bar), it MUST look and behave the same in both, so a later change to one is made the same way in the other.

**Frame**

- **FR-005**: Every page inside a shop MUST be shown inside one frame: top bar, breadcrumbs, title row, content and footer. The "shop doesn't exist" screen MUST use the theme, typeface and a card, without the frame.
- **FR-006**: The top bar MUST show the shop's name, the Products link, the theme menu, and either the account menu (Account, Sign out) for a signed-in customer or a Sign in button for a visitor.
- **FR-007**: For a signed-in customer, the shop's name MUST come from what the storefront already loads with the signed-in account; the storefront MUST NOT make an extra call for it.
- **FR-008**: Breadcrumbs MUST start at Home, end with the current page (the product's name on a product page, Home alone on Home), link every crumb except the last, and be announced as breadcrumbs to screen readers.
- **FR-009**: The footer MUST show the shop's name, the app version and "© {current year}" with the same owner name as the backoffice's footer.
- **FR-010**: The sign-in failure, "having trouble" and "sign-in unavailable" messages MUST keep their wording and Try again actions and use the theme's error and surface colors.
- **FR-011**: At phone width, the top bar's links MUST move behind a menu button, the content MUST fit without sideways scrolling except inside the table, and the shop name MUST be shortened.

**Catalog**

- **FR-012**: The catalog MUST behave the same as the backoffice's shared table (feature 035): search on Enter or the search button only, trimmed text, restart from page 1 on a new search or page size, 10/25/50 rows per page with 25 by default, the range with the total, pages already seen shown without a request, the next page fetched in the background, only the newest response shown, and a restart from page 1 when the paging position is no longer valid.
- **FR-013**: The catalog MUST show its loading, no-access, error and empty states inside the table's card, with Try again and Clear filters as in the backoffice.
- **FR-014**: The catalog's own copy of the table, search, state and paging logic MUST be removed in favor of one shared implementation that behaves as the backoffice's.

**Pages**

- **FR-015**: Home MUST show a welcome card with Sign in for a visitor, and a card per area (icon, name, short description, link) for a signed-in customer.
- **FR-016**: The product page MUST show the product's name as the page title and its price with currency, SKU and description on a card; its not-available and error states MUST appear inside that card.
- **FR-017**: Account MUST show the customer's email and shop on a card.
- **FR-018**: A page that needs sign-in MUST show its sign-in prompt on a card with a filled Sign in button.

**Theme**

- **FR-019**: A theme menu MUST offer Light, Dark and System, and the same preset colors as the backoffice, shown as named swatches, with the same default.
- **FR-020**: The chosen mode and color MUST be saved in the browser, apply to every page and overlay, survive reloads and sign-out, and be applied before the first paint. The storefront's choice MUST be kept apart from the backoffice's.
- **FR-021**: With no saved choice, the storefront MUST use System and the default color; an unknown saved value MUST fall back to the default.
- **FR-022**: System mode MUST follow the computer's light or dark setting while the storefront is open.
- **FR-023**: Every mode and color combination MUST meet WCAG 2.1 AA contrast for text and controls.

**Unchanged behavior**

- **FR-024**: The feature MUST NOT change what any page does: the same data, sign-in rules (signed-in customers only, except Home), searches, messages, routes and the service each part of a screen calls.
- **FR-025**: The storefront MUST NOT hold lists of business data; theme colors and modes are display settings, not business data.
- **FR-026**: The backoffice MUST keep its current look and behavior; its screenshot checks MUST pass with the current approved pictures.

**Visual checks**

- **FR-027**: The end-to-end checks MUST check the key storefront pages (Home as a visitor, Home signed in, Products, a product page, Account) for the frame, cards, outlined fields, typeface, icon font and requests to outside services, and their contrast in every mode and color. They MUST NOT rely on committed pictures (owner decision 2026-12-19).

### Key Entities

- **Theme choice**: the mode (Light, Dark, System) and the preset color picked in one browser for the storefront. It is kept in that browser only, apart from the backoffice's, and is not tied to the person or the shop.
- **Preset color**: a named Material color that becomes the storefront's main color; the list and the default are the backoffice's.
- **Breadcrumb trail**: the path from Home to the current page, with the product's name on a product page.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of text fields, dropdowns and search boxes in the storefront are outlined, checked on every page.
- **SC-002**: Every page inside a shop shows the top bar with the shop's name, breadcrumbs, a title row and the footer.
- **SC-003**: A customer identifies which shop they are in within 2 seconds of opening any page.
- **SC-004**: Loading any storefront page makes no requests to outside services.
- **SC-005**: A theme choice is still applied after a reload and after signing out and in, in 100% of checks, with no flash of the other mode.
- **SC-006**: Every mode and color combination passes an automated WCAG 2.1 AA contrast check on the key storefront pages.
- **SC-007**: The storefront checks fail when the catalog's search field is switched back to the filled style.
- **SC-008**: The catalog passes the same paging, search and state checks as the backoffice's shared table, and going back to a page already seen or pressing Next after the background fetch shows the page without waiting on the network.
- **SC-009**: No storefront page's behavior changes: every existing storefront unit and end-to-end test passes, changed only where it checks text or structure the frame replaces, and every backoffice test and screenshot check passes unchanged.

## Assumptions

- "The same" means the storefront takes the backoffice's approved design as it is, with nothing storefront-specific added: same controls, typeface, icons, frame parts, cards, theme menu with the same preset colors, and the same table in the catalog. A storefront look of its own (shop logo, brand color chosen by the shop, product pictures, a product grid) is a later feature.
- The catalog stays a table with the columns it has today (SKU, name, price), as the backoffice's tables are.
- There is no side menu: the storefront has two areas (Products and Account), which fit in the top bar.
- Before sign-in the storefront knows only the shop's address name, so a visitor sees that; showing the real name to visitors would need a new public route in Identity and the gateway and is left for later. The owner asked for the feature to be finished without questions, so this was decided during specification.
- The signed-in account the storefront loads already carries the shop's name (added in 033 for every signed-in user with a shop), so signed-in customers need no server change.
- The footer's owner name is the same as the backoffice's ("Inventory and Order"); the version is the storefront's build version.
- Identity's own sign-in and register pages are not part of this feature; they keep their current look in both apps.
- Theme choices are kept per browser, so they do not follow a person to another computer and need no server changes.
- No storefront pictures are committed (owner decision 2026-12-19); the backoffice keeps its approved pictures unchanged.
- Page behavior, message texts and routes stay as they are; only the frame, layout, controls' look and the catalog's table change.
