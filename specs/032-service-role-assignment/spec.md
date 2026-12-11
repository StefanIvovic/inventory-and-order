# Feature Specification: One Access page for roles in every service

**Feature Branch**: `032-service-role-assignment/01-spec` (one branch per pull request, `032-service-role-assignment/NN-step`)

**Created**: 2026-12-11

**Status**: Draft

**Input**: User description: "Backoffice screen for assigning Inventory and Product roles to staff members". Owner decision 2026-12-11: one page with the roles and permissions of every service, not one page per service. The Users page's Roles button and the Roles page move into it. The page starts with today's services and must take later ones.

## User Scenarios & Testing *(mandatory)*

The users are the people who run a tenant's backoffice. Each service has its own roles: Identity decides who manages users, Product who manages products, Inventory who handles stock. The Users page assigns Identity's roles only. Product's and Inventory's roles can be assigned today only by calling their APIs directly, so an admin who adds a warehouse worker has no way in the backoffice to let that person receive stock.

This feature adds one Access page for every service that has roles: Identity, Product and Inventory today, and later ones such as Order and Payment when they are built. A tab for each service lists the staff and the roles they hold there. Opening a person shows their roles in every service, with what each role allows, and that is where roles are given and removed. Each person using the page sees only the services in which they may assign roles.

### User Story 1 - Set up a person in one place (Priority: P1)

A tenant admin opens Access, finds a new staff member, and opens their roles. They see Identity, Product and Inventory one under another, and give the person Operator in Inventory and Viewer in Product without leaving the page.

**Why this priority**: This is the blocked case. The Operator role is enough to receive stock since feature 031, but nobody can hand it out in the backoffice.

**Independent Test**: Add a staff user on the Users page. On Access, give them Inventory's Operator and Product's Viewer. Signed in as that user, receive stock and open the Products page.

**Acceptance Scenarios**:

1. **Given** an admin who may assign roles in all three services, **When** they open a person's roles, **Then** they see a section for each service, with every role it offers, what each role allows, and the roles the person holds marked.
2. **Given** a person with no Inventory role, **When** the admin gives them Operator, **Then** it is shown as held, and the person's next action in Inventory is allowed without signing in again.
3. **Given** a person with a role, **When** the admin removes it, **Then** it is shown as not held, and the person's next action that needs it is refused.
4. **Given** an admin, **When** they try to remove their own Administrator role in Identity or Product, or their own Manager role in Inventory, **Then** it is refused with a message saying why, and the role stays marked.
5. **Given** a change made in a person's roles, **When** the admin closes them, **Then** the list shows the new roles.

---

### User Story 2 - Run one service's team (Priority: P1)

An Inventory Manager with no role in Identity or Product opens Access. They see only Inventory, and manage their team's Inventory roles.

**Why this priority**: Each service decides who may hand out its roles. Someone responsible for one service must not need a role in another to do it, and must not see or change the others.

**Independent Test**: Give a staff user only Inventory's Manager role. Signed in as them, open Access, see Inventory alone, and give a colleague Operator.

**Acceptance Scenarios**:

1. **Given** a user who may assign roles in one service only, **When** they open Access, **Then** only that service's tab is offered, and a person's roles show only that service.
2. **Given** that user, **When** they give or remove one of that service's roles, **Then** it works like in User Story 1.
3. **Given** a user who may not assign roles in any service, **When** they open Access, **Then** the page says they don't have access, and shows no staff.

---

### User Story 3 - Find a person and see who has access (Priority: P2)

The admin searches staff by email, or filters by role to see, for example, everyone who manages Inventory.

**Why this priority**: A small team fits on one page without it. A larger one needs it, and reviewing who has access is the other half of handing it out.

**Independent Test**: With 30 staff, search the start of one email and find that person. On the Inventory tab filter by Manager and see only Managers.

**Acceptance Scenarios**:

1. **Given** the search box, **When** the admin types the start of an email and presses Enter or the search button, **Then** the matching staff are listed, ignoring case. Nothing is searched while they type.
2. **Given** a service's tab, **When** the admin filters by one of its roles, **Then** only staff who hold that role are listed.
3. **Given** a search on one tab, **When** the admin switches to another, **Then** the search text is kept, and the role filter starts at "Any", because each service has its own roles.
4. **Given** more staff than fit on one page, **When** the admin moves between pages, **Then** nobody is repeated or skipped.
5. **Given** a search with no matches, **When** it finishes, **Then** the page says nobody matches, and that someone added moments ago can take a few seconds to appear.

---

### User Story 4 - One place for roles (Priority: P3)

Roles are managed only on Access. The Users page adds and disables staff, and the separate Roles page is gone.

**Why this priority**: Two places that change the same roles would confuse people, but the new page is useful before the old ones are removed.

**Independent Test**: The menu has Access and no Roles. The Users page has no Roles button, and adding and disabling staff work as before.

**Acceptance Scenarios**:

1. **Given** the menu, **When** tenant staff open it, **Then** it offers Access and no longer offers Roles.
2. **Given** the Users page, **When** an admin uses it, **Then** it still lists, searches, filters, adds and disables staff and shows their Identity roles, but has no button to change roles.

---

### User Story 5 - A later service joins the page (Priority: P3)

When a new service with its own roles is built, it appears on Access as one more tab and one more section, and works like the others.

**Why this priority**: More services are planned. Nothing is blocked today, but a page built around exactly three services would have to be reworked for each new one.

**Independent Test**: In a test, add a made-up fourth service with its own roles to the page's list of services. Its tab and section appear and work, with no other change to the page.

**Acceptance Scenarios**:

1. **Given** a new service that answers the same role questions as the others, **When** it is added to the page's list of services, **Then** its tab and section appear for those who may assign its roles, and everything in User Stories 1 to 3 works for it.
2. **Given** a service with role names and refusals no other service has, **When** it is on the page, **Then** its own names and messages are shown.

---

### Edge Cases

- **One service is down**: its tab, and its section in a person's roles, say it is unavailable and offer Try again. The other services keep working.
- **Staff added moments ago**: Product and Inventory learn about a new user shortly after Identity creates them. Until then that service's section says it doesn't know the person yet and offers Try again, and its tab doesn't list them.
- **Disabled staff**: not listed on any tab, because they cannot use any service. If someone is disabled while their roles are open, giving them a role is refused with "The user is disabled."
- **Customers**: never listed, and never given staff roles.
- **Email not known yet**: a service can learn that a user exists before it learns their email. That user is still listed, after the others and marked as having no email yet, so nobody with access is hidden.
- **Two admins at once**: giving a role that is already held, or removing one that is already gone, succeeds and changes nothing.
- **Losing the right to assign while the page is open**: the next change is refused with a message, and the role is shown as it was.
- **Platform admin**: belongs to no tenant, so the page is not offered to them.

## Requirements *(mandatory)*

### Functional Requirements

**The page**

- **FR-001**: The backoffice MUST have one Access page, reachable from the menu by tenant staff and not offered to platform admins.
- **FR-002**: The page MUST have a tab for each service in which the user may assign roles, and no tab for the others. The services are Identity, Product and Inventory to begin with.
- **FR-003**: A tab MUST list the tenant's active staff with their email and the roles they hold in that service. It MUST NOT list customers, disabled users or another tenant's users.
- **FR-004**: Opening a person MUST show their roles in every service in which the user may assign roles, whichever tab they were opened from.
- **FR-005**: Each tab and each section MUST get its data from its own service only. A service that fails or refuses MUST NOT stop the others from working.

**Assigning**

- **FR-006**: An admin MUST be able to give and remove each role a service offers. A person MAY hold several roles in one service.
- **FR-007**: Role names and what each role allows MUST come from the service they belong to. The backoffice holds no list of roles.
- **FR-008**: A role change MUST apply from the person's next request, without signing in again.
- **FR-009**: An admin MUST NOT be able to remove from themselves the role that lets them assign roles: Administrator in Identity and Product, Manager in Inventory. The page MUST say why.
- **FR-010**: If a change fails, the page MUST say so and show the role as it was before.

**The services**

- **FR-011**: Product and Inventory MUST each offer a staff list, and one person's roles, from their own data and their own copy of the tenant's users.
- **FR-012**: In Product and Inventory, the staff list and a person's roles MUST be available only to those who may assign that service's roles: Administrator in Product, Manager in Inventory. Everyone else MUST be refused, and MUST NOT see staff emails.
- **FR-013**: Each staff list MUST be searchable by the start of the email, ignoring case, and filterable by one role. The search runs only on Enter or the search button. Search text is limited to 256 characters, and longer text is refused as invalid.
- **FR-014**: Each staff list MUST be ordered by email and paged without repeats or gaps, 25 at a time by default and at most 100.

**What it replaces**

- **FR-015**: The Users page MUST lose its Roles button and otherwise keep working as it does now.
- **FR-016**: The Roles page and its menu entry MUST be removed once Access shows what each role allows.

**Later services**

- **FR-017**: Every service on the page MUST answer the same questions in the same way: which roles it has and what each allows, whether the user may assign them, its staff list, one person's roles, and giving and removing a role. The plan MUST write this down as one contract that a new service follows.
- **FR-018**: Adding a service MUST take one new entry in the page's list of services, and no other change to the page. The page MUST NOT treat any service differently by name, role or message.
- **FR-019**: The reason a service gives for refusing a change MUST be shown as that service words it, so a new service's reasons need no change to the page.

### Key Entities

- **Local user**: a service's read-only copy of a user Identity owns: who they are, whether they are staff, their email and whether they are disabled. It already exists in Product and Inventory, and this feature only reads it.
- **Role assignment**: a role a user holds in one service. It already exists in all three services, and each owns its own.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: An admin gives a new staff member the Operator role and that person receives stock, using only backoffice screens.
- **SC-002**: Finding a person by email and giving them a role in two services takes under 30 seconds, on one page.
- **SC-003**: A staff member added on the Users page can be given Product and Inventory roles within 5 seconds in normal operation.
- **SC-004**: With 100,000 users in a tenant, customers included, a page of any tab's list appears in under 1 second.
- **SC-005**: A user with only Inventory's Manager role manages Inventory roles on the page, start to finish, without any other role.
- **SC-006**: With one service stopped, roles in the other two can still be changed on the page.
- **SC-007**: In no test does a person without the right to assign a service's roles see that service's staff list on this page.
- **SC-008**: A made-up fourth service is added to the page in a test with one new entry and no other change to the page.

## Assumptions

- **A tab per service instead of one combined list**: a combined list would have to come from Identity. An Inventory Manager without an Identity role could not open it, and it could not be filtered by another service's roles.
- **The list of services is kept in the backoffice**: one entry per service, next to the menu entries, saying which service to ask. A new service's screens need a backoffice change anyway. Roles, what they allow, people and messages all come from the services.
- **Who sees the list**: Product's Viewer may see which roles exist, but the list also shows colleagues' emails, so it stays with those who may assign roles. Identity's Viewer keeps seeing staff on the Users page, as today.
- **Viewers lose the Roles page**: Identity's Viewer can read there today what Identity's roles allow. After this feature that is shown only on Access, to those who may assign roles.
- **Assigning and removing already work**: all three services have these operations. New are the staff list and a person's roles in Product and Inventory, and the page.
- **First admin**: a new tenant's first admin is already Administrator in Identity and Product and Manager in Inventory, so they see all three tabs.
- **Constitution wording**: principle I used to say that "a screen" gets its data from the service it belongs to. The Access page belongs to no single service. Each part of it does, and only that service's roles apply to it, which is what the rule protects. Version 1.10.1 of the constitution says "each part of a screen" for this reason (PR #89).
- **Out of scope**: building Order, Payment or any other new service, new roles or changed permissions, giving roles while adding a staff user, changing several people at once, a history of role changes, enabling disabled users, and the shared table component.
- **Delivery**: as small pull requests, one kind of change each, following the constitution, with the first being this spec.
