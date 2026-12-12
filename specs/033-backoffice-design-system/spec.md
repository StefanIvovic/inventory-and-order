# Feature Specification: Backoffice design system on Material 3

**Feature Branch**: `033-backoffice-design-system/01-spec` (one branch per pull request, `033-backoffice-design-system/NN-step`)

**Created**: 2026-12-12

**Status**: Draft

**Input**: User description: "Backoffice design system on Material 3." Owner feedback 2026-12-12: the backoffice has no design system and looks messy; only the side menu is good. It needs a top bar that says "Backoffice – {company name}" so the user knows where they are, a footer, breadcrumbs, a color picker for theming, light and dark mode, and cards to bring out the data being looked at. Controls (fields, dropdowns, buttons, icons) must look like Material Design; fields must be outlined, without a gray background. Owner decisions 2026-12-12: backoffice only for now (storefront later); theme choices are saved per browser; the footer shows the app name, version and copyright; the shop's name comes with the sign-in (Identity adds it, the gateway returns it with the signed-in account), which is the only server change.

## User Scenarios & Testing *(mandatory)*

The users are the people who run the backoffice: the platform admin, who manages tenants, and each tenant's staff, who manage users, roles, products, warehouses, stock and currencies. Today every page is built differently. Fields are filled gray boxes, text uses the computer's system font, there are no icons, the colors are fixed and light only, and lists and forms sit directly on the page background. Nothing on screen says which shop the user is working in, and nothing shows where a page sits in the backoffice.

This feature gives the backoffice one Material Design look that every page follows: one frame around every page (top bar, side menu, breadcrumbs, page title, footer), data on cards, Material controls with icons, and a theme the user can switch between light and dark and recolor.

### User Story 1 - Controls look and behave like Material Design (Priority: P1)

A staff member opens Add staff user. The fields are outlined Material fields with floating labels, not gray boxes. Buttons, dropdowns, switches, tabs, menus and dialogs use Material's font, shapes and states, and actions carry Material icons.

**Why this priority**: It is the owner's main complaint, and every later change builds on these controls.

**Independent Test**: Open every dialog and every page with a form or filter. Each text field, dropdown and search box is outlined, with no filled background, and all text uses the Material font.

**Acceptance Scenarios**:

1. **Given** any page or dialog with a text field, dropdown or search box, **When** it is shown, **Then** the field is outlined with a floating label and no filled background, in its empty, focused, filled, disabled and error states.
2. **Given** any page, **When** it is shown, **Then** all text uses the Material typeface and type scale (title, body, label), not the computer's system font.
3. **Given** a page action such as add, search, edit, disable, roles, receive or adjust, **When** it is shown, **Then** it carries the matching Material icon; buttons that show only an icon have an accessible name and a tooltip.
4. **Given** a page's main action and its secondary actions, **When** they are shown, **Then** the main action is a filled button and secondary actions are text or outlined buttons, the same way on every page.
5. **Given** a slow or offline network for outside sites, **When** the backoffice loads, **Then** the font and icons still show, because the backoffice serves them itself.

---

### User Story 2 - Always know where I am (Priority: P1)

A staff member signs in. The top bar says "Backoffice – Demo Shop". Breadcrumbs under it read Home › Access › Inventory while they look at Inventory's tab on Access. The page title "Access" sits in a title row, and a footer at the bottom shows the app name, version and copyright.

**Why this priority**: The owner works across several shops (demo, tst) and cannot tell them apart today; this frame is also where the theme controls live.

**Independent Test**: Sign in as the admins of two shops in turn and open the same page: the top bar names each shop. Open every menu entry: each shows breadcrumbs that end with the page, a title row and the footer.

**Acceptance Scenarios**:

1. **Given** a staff member of a shop, **When** any page is shown, **Then** the top bar shows "Backoffice – {shop name}".
2. **Given** the platform admin, **When** any page is shown, **Then** the top bar shows "Backoffice – Platform".
3. **Given** any page reached from the menu, **When** it is shown, **Then** breadcrumbs start at Home and end with the page's name; earlier crumbs are links and the last one is not.
4. **Given** a page with tabs (Access), **When** the user switches tab, **Then** the last crumb names the tab (Home › Access › Inventory), and the address keeps the tab so reloading or sharing the link opens the same tab.
5. **Given** any page, **When** it is shown, **Then** a title row shows the page name and holds the page's main action (for example Add staff user, Create product, Add warehouse) at its end.
6. **Given** any page, **When** it is shown, **Then** a footer shows "Backoffice", the app version, and a copyright line with the current year.
7. **Given** the side menu, **When** it is shown, **Then** every entry has an icon, and the current page's entry is highlighted.
8. **Given** a phone-width screen, **When** a page is shown, **Then** the menu opens from a menu icon in the top bar, the shop name is shortened with the full name on hover or long press, and the breadcrumbs show at least the current page.

---

### User Story 3 - Data stands out on cards (Priority: P2)

A staff member opens Products. The search and filters sit on one card, the product table on another, with even spacing and aligned buttons. The same layout is used on Users, Access, Tenants, Warehouses, Stock and Currencies.

**Why this priority**: It makes the data readable and the pages consistent, but the pages work without it.

**Independent Test**: Open every page: its filter bar, list and any detail area are each on a card on the page background, with the same spacing between and inside cards on every page.

**Acceptance Scenarios**:

1. **Given** any list page, **When** it is shown, **Then** the search and filters are on one card and the list with its paging is on another.
2. **Given** a list with no results, an error or a loading state, **When** it is shown, **Then** the message appears inside the list's card, in the same place and style on every page.
3. **Given** the Home page, **When** it is shown, **Then** it shows a card for each area the user may open, each with the area's icon, name and a short description, linking to that page.
4. **Given** any page, **When** it is shown, **Then** spacing between cards, inside cards and between controls follows one spacing scale, and buttons in a row line up.

---

### User Story 4 - Light, dark and my own color (Priority: P3)

A staff member who works at night opens the theme menu in the top bar and picks Dark. Every page, dialog and menu turns dark. They pick a green color instead of blue, and the backoffice uses green for its main color. The next day, in the same browser, the backoffice opens dark and green.

**Why this priority**: The owner asked for it, but it matters only once the look is consistent.

**Independent Test**: Pick Dark and a color, reload, sign out and in again: both stay. Open the backoffice in another browser: it uses the defaults.

**Acceptance Scenarios**:

1. **Given** the theme menu, **When** the user opens it, **Then** they can choose Light, Dark or System, and one color from a set of preset colors, each shown as a swatch with its name.
2. **Given** System is chosen, **When** the computer switches between light and dark, **Then** the backoffice follows without a reload.
3. **Given** a choice is made, **When** the user reloads, signs out and in, or opens a new tab in the same browser, **Then** the choice is kept, and the page opens in the chosen theme without first flashing the other one.
4. **Given** a browser that has never chosen, **When** the backoffice opens, **Then** it uses System and the default color.
5. **Given** any theme and color, **When** any page, dialog, menu, table, chip or error is shown, **Then** text and controls keep at least the contrast the accessibility standard requires (WCAG 2.1 AA).
6. **Given** the sign-in screen and the "unavailable" screen, **When** they are shown, **Then** they use the chosen theme too.

---

### User Story 5 - The look cannot drift silently (Priority: P3)

A developer changes a page. The automated checks compare key pages with approved pictures in light and dark, and fail when the look changes without the pictures being approved again.

**Why this priority**: It keeps the design system in place for later features, such as the shared table.

**Independent Test**: Change a field back to the filled style: the visual check fails and names the page.

**Acceptance Scenarios**:

1. **Given** the key pages (sign-in, Home, Users, Access with the roles dialog open, Products, Stock), **When** the end-to-end checks run, **Then** each is compared with an approved picture in light and in dark.
2. **Given** a change to how a key page looks, **When** the checks run, **Then** they fail and show the difference until new pictures are approved in the same pull request.

### Edge Cases

- The browser cannot save the theme (storage blocked or private mode): the backoffice uses the defaults and works normally, without an error.
- A saved color no longer exists in the preset list: the default color is used.
- The shop's name cannot be loaded: the top bar shows "Backoffice" alone, and the page still works.
- A very long shop name: it is shortened with an ellipsis, and the full name shows on hover.
- An address that matches no page shows Home, with Home as the only crumb.
- Dialogs, menus, tooltips, snack bars and the loading bar follow the chosen theme, including when opened while the theme changes.
- Dark mode with error, warning and success colors: still readable, and still distinguishable from each other.
- Keyboard users can reach the theme menu, the breadcrumbs and the menu, and see a visible focus on each.
- The user can only see the menu entries, Home cards and actions they could see before; the frame shows nothing their permissions hide today.

## Requirements *(mandatory)*

### Functional Requirements

**Material controls**

- **FR-001**: Every text field, dropdown and search box in the backoffice MUST use Material's outlined style, with no filled background, in every state.
- **FR-002**: All text MUST use the Material typeface and type scale; the computer's system font MUST NOT be used.
- **FR-003**: The backoffice MUST serve its typeface and icon set itself; loading a page MUST NOT make requests to outside services.
- **FR-004**: Actions MUST carry Material icons from one icon set; an icon-only button MUST have an accessible name and a tooltip.
- **FR-005**: On every page and dialog the main action MUST be a filled button and other actions text or outlined buttons; a destructive action (such as Disable) MUST use the error color.
- **FR-006**: Buttons, dropdowns, switches, tabs, chips, menus, dialogs, tables and snack bars MUST use Material components and states only; no page may restyle them with its own colors, fonts or shapes.

**Frame**

- **FR-007**: Every signed-in page MUST be shown inside one frame: top bar, side menu, breadcrumbs, title row, content and footer.
- **FR-008**: The top bar MUST show "Backoffice – {shop name}" for a shop's staff and "Backoffice – Platform" for the platform admin, the signed-in account with its menu (sign out), and the theme menu.
- **FR-009**: The shop's name MUST come from Identity, the service that owns shops, for the signed-in user's own shop only. Identity MUST include the shop's name in what it tells the gateway at sign-in (not in what Product, Inventory and later services receive), and the gateway MUST return it with the signed-in account the backoffice already loads; the platform admin has no shop name. The backoffice MUST NOT make an extra call for it.
- **FR-010**: Every side menu entry MUST have an icon; the menu MUST keep today's entries, order and permission rules.
- **FR-011**: Breadcrumbs MUST start at Home, end with the current page (and the current tab where a page has tabs), link every crumb except the last, and be announced as breadcrumbs to screen readers.
- **FR-012**: Access's selected tab MUST be part of the address, so a link or reload opens the same tab.
- **FR-013**: Every page MUST have a title row with the page name and, at its end, the page's main action when the user may perform it.
- **FR-014**: A footer MUST show "Backoffice", the app version and "© {current year}" followed by the owner's name.

**Surfaces and layout**

- **FR-015**: On every page, filters, lists and detail areas MUST each sit on a card; empty, loading and error messages MUST appear inside the card they concern.
- **FR-016**: Home MUST show a card per area the user may open (icon, name, short description, link), following the same rules as the menu.
- **FR-017**: All spacing MUST follow one spacing scale, and all pages MUST use the same maximum content width and page margins.
- **FR-018**: At phone width, the menu MUST collapse behind a menu button, the content MUST fit without sideways scrolling except inside tables, and the shop name MUST be shortened.

**Theme**

- **FR-019**: A theme menu MUST offer Light, Dark and System, and a set of at least six preset colors shown as named swatches.
- **FR-020**: The chosen mode and color MUST be saved in the browser, apply to every page, dialog and overlay, survive reloads and sign-out, and be applied before the first paint.
- **FR-021**: With no saved choice, the backoffice MUST use System and the default color; an unknown saved value MUST fall back to the default.
- **FR-022**: System mode MUST follow the computer's light or dark setting while the backoffice is open.
- **FR-023**: Every mode and color combination MUST meet WCAG 2.1 AA contrast for text and controls.
- **FR-024**: The sign-in and "unavailable" screens MUST use the chosen theme, typeface and cards.

**Unchanged behavior**

- **FR-025**: Apart from FR-009 and FR-012, the feature MUST NOT change what any page does: the same data, permissions, searches (on Enter or the search button only), paging, messages and the service each part of a screen calls.
- **FR-026**: The backoffice MUST NOT hold lists of business data; theme colors and modes are display settings, not business data.

**Visual checks**

- **FR-027**: The end-to-end checks MUST compare the key pages (sign-in, Home, Users, Access with the roles dialog open, Products, Stock) with approved pictures in light and dark, and fail on any difference beyond a small tolerance.

### Key Entities

- **Theme choice**: the mode (Light, Dark, System) and the preset color picked in one browser. It is kept in that browser only and is not tied to the person or the shop.
- **Preset color**: a named Material color that becomes the backoffice's main color; the list is fixed in the backoffice, as display settings rather than business data.
- **Breadcrumb trail**: the path from Home to the current page and tab, built from the page's place in the menu.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of text fields, dropdowns and search boxes in the backoffice are outlined, checked on every page and dialog.
- **SC-002**: Every signed-in page shows the top bar with the shop's name, breadcrumbs, a title row and the footer.
- **SC-003**: A person who works in two shops identifies which shop they are in within 2 seconds of opening any page.
- **SC-004**: Loading any backoffice page makes no requests to outside services.
- **SC-005**: A theme choice is still applied after a reload and after signing out and in, in 100% of checks, with no flash of the other mode.
- **SC-006**: Every mode and color combination passes an automated WCAG 2.1 AA contrast check on the key pages.
- **SC-007**: The visual checks of the key pages fail when a field is switched back to the filled style.
- **SC-008**: No page's behavior changes: every existing unit and end-to-end test passes, changed only where it checks text or structure the frame replaces.

## Assumptions

- Backoffice only. The storefront gets the same design system in a later feature, following the owner's decision.
- Theme choices are kept per browser, so they do not follow a person to another computer and need no server changes.
- The preset colors are Material's ready-made palettes (for example azure, blue, green, cyan, violet, orange, red, rose); the default stays azure, as today.
- The footer's owner name is the product name, "Inventory and Order", until the owner names a company; the version is the backoffice's build version.
- Shop names cannot be changed today (Identity creates and lists shops only), so a name taken at sign-in stays correct for the session. If renaming is added later, the new name shows after the next sign-in.
- People signed in before the change have no shop name in their session; they see "Backoffice" alone until they sign in again (the same as the edge case of a name that cannot be loaded).
- The approved pictures are taken in the e2e environment, which runs in containers, so fonts and rendering are the same on every machine and in CI.
- Page behavior, texts of messages and routes stay as they are; only the frame, layout, controls' look, and the Access tab address change.
