# Tasks: Backoffice design system on Material 3

**Input**: Design documents from `specs/033-backoffice-design-system/`

**Prerequisites**: plan.md (pull request table), spec.md, research.md, data-model.md, contracts/session-and-theme.md, quickstart.md

**Tests**: Included. Write each test first and see it fail. Backoffice unit tests run in the Node image (README "Tests"), never on the host; e2e only through `./scripts/e2e.ps1`.

**Global rules**:
- Each phase below is **one pull request** on its own branch `033-backoffice-design-system/NN-step` from `master`. Start a phase only after the previous one is merged.
- A pull request holds one kind of change.
- Before opening each pull request: rebuild, run the affected tests; for UI and test pull requests also the backoffice lint and build, and `./scripts/e2e.ps1`. Note the initial bundle size against research.md R11.
- No comments (SCSS, HTML and the boot script included); no attribution; page behavior unchanged (FR-025); searches on Enter or the button only; each part of a screen calls only its own service.
- Backoffice paths are relative to `src/web/backoffice/`; Identity paths to `src/services/Identity/`; gateway paths to `src/gateway/`.

---

## Phase 1 — PR 01 `01-spec` (docs)

- [ ] T001 Commit spec.md, plan.md, research.md, data-model.md, contracts/, quickstart.md, checklists/ and tasks.md in `specs/033-backoffice-design-system/`, docs only, and open the pull request

---

## Phase 2 — PR 02 `02-identity-tenant-name` (sign-in) [US2]

**Goal**: Identity's identity token carries the shop's name (research.md R7, contracts/session-and-theme.md "Identity").

**Independent test**: a shop's staff member's identity token has `tenant_name`; the access token does not; the platform admin's tokens have none.

- [ ] T002 [US2] Tests first in `Identity.Tests/Flow/IdentityTokenClaimsTests.cs`: a tenant user's identity token has `tenant_name` equal to the tenant's name, after sign-in and after a refresh; the access token has no `tenant_name`; the platform admin's identity token has none; a customer's identity token has it. See them fail
- [ ] T003 [US2] `Identity.Api/Protocol/PrincipalFactory.cs`: read the user's tenant name and set `tenant_name` (a constant next to `SecurityStampClaim`) for users with a tenant, destination identity token only. T002 green; full Identity suite green

---

## Phase 3 — PR 03 `03-gateway-tenant-name` (session) [US2]

**Goal**: the gateway's signed-in user includes `tenantName` (contracts/session-and-theme.md "Gateway").

**Independent test**: `GET /bff/backoffice/user` returns `tenantName` for a shop's staff and `null` for the platform admin.

- [ ] T004 [P] [US2] Tests first in `Gateway.Tests/SignInTests.cs` (`SignInSetsOnlyTheSessionCookieAndTheUserEndpointShowsTheUser`, `PlatformAdminHasNoTenant`) and `Gateway.Tests/StorefrontSignInTests.cs`: `tenantName` from the identity token's `tenant_name`, `null` when absent. Extend the fake Identity in `Gateway.Tests/Fakes/` to issue the claim. See them fail
- [ ] T005 [US2] `Gateway.Api/Bff/BffEndpoints.cs`: `SessionUser.TenantName` from the `tenant_name` claim. T004 green; full gateway suite green

---

## Phase 4 — PR 04 `04-material-foundation` (UI) [US1]

**Goal**: Material controls: outlined fields, Roboto, Material Symbols, one type and spacing scale (research.md R2, R3, R9).

**Independent test**: every field, dropdown and search box is outlined; text is in Roboto; `<mat-icon>add</mat-icon>` shows the icon; the page makes no requests to outside hosts.

- [ ] T006 [US1] Tests first: `src/app/app.config.spec.ts` (new): the form field default is `outline` with dynamic subscript, and the icon registry's default font set class is `material-symbols-outlined`. See them fail
- [ ] T007 [US1] `package.json` and `package-lock.json` (installed in the Node image): `@fontsource/roboto` 5.3.1 and `@material-symbols/font-400` 0.51.0, exact versions
- [ ] T008 [US1] `src/styles.scss`: import Roboto 400/500/700 (latin, latin-ext) and Material Symbols Outlined; theme `plain-family` and `brand-family` `Roboto, sans-serif`; spacing variables `--space-1`…`--space-6`; content width and page margins
- [ ] T009 [US1] `src/app/app.config.ts`: `MAT_FORM_FIELD_DEFAULT_OPTIONS` and an initializer setting the icon font set class. T006 green
- [ ] T010 [US1] Remove any `appearance=` from templates under `src/app/`; check with the dev build that the font files are emitted with the app and that `security-headers.conf` needs no change

---

## Phase 5 — PR 05 `05-theme` (UI) [US4]

**Goal**: Light, Dark, System and eight palettes, saved per browser, applied before first paint (research.md R4–R6).

**Independent test**: pick Dark and Green, reload: still dark and green; with storage blocked the defaults apply without an error.

- [ ] T011 [P] [US4] Tests first: `src/app/theme/theme.service.spec.ts`: defaults per data-model.md `Theme choice.mode` and `Theme choice.palette`; unknown or unreadable stored values fall back; a choice is written to `backoffice.theme` and applied to `<html>` (`color-scheme`, `data-palette`); storage that throws is ignored. `src/app/theme/theme-menu.spec.ts`: the menu lists the three modes and the eight palettes with names and swatches, marks the current ones, and calls the service. See them fail
- [ ] T012 [US4] `src/app/theme/palettes.ts`: the eight codes and names of data-model.md `Theme choice.palette`, azure first
- [ ] T013 [US4] `src/app/theme/theme.service.ts` per contracts/session-and-theme.md "Backoffice: theme storage"
- [ ] T014 [US4] `src/styles.scss`: `theme-type: color-scheme`; one `html[data-palette="<code>"]` rule per palette with only the color part of the theme; remove the fixed `color-scheme: light`
- [ ] T015 [US4] `public/theme-boot.js` and a `<script src="theme-boot.js">` in `src/index.html` `<head>`: apply the stored choice before the app starts, never throw
- [ ] T016 [US4] `src/app/theme/theme-menu.ts` and its place in `src/app/shell/shell.ts`'s top bar (a `palette` icon button with a tooltip); sign-in and "unavailable" screens follow the theme through `<html>`. T011 green

---

## Phase 6 — PR 06 `06-frame` (UI) [US2]

**Goal**: one frame on every page: top bar with the shop name, menu icons, breadcrumbs, page header component, footer, Access tab in the address, Home cards (research.md R8).

**Independent test**: as the demo admin every page shows "Backoffice – Demo Shop", breadcrumbs ending in the page, and the footer; Access › Inventory survives a reload.

- [ ] T017 [P] [US2] Tests first: `src/app/shell/shell.spec.ts`: top bar text for the three cases of contracts/session-and-theme.md "Backoffice: top bar text", a long name has the full name as `title`, every menu entry has its icon, handset shows a `menu` icon button. `src/app/layout/breadcrumbs.spec.ts`: Home only on Home and unknown addresses; Home › page; Home › Access › tab; links on all crumbs but the last; `nav` with `aria-label="Breadcrumb"` and `aria-current="page"`. `src/app/layout/page-header.spec.ts`: title as `h1` and projected actions at the end. `src/app/layout/app-footer.spec.ts`: "Backoffice", the version from `package.json`, "© {year} Inventory and Order". `src/app/home/home.spec.ts`: a card per visible entry with icon, name, description and link, following the menu's rules. `src/app/access/access-page.spec.ts`: `?service=` selects the tab, switching writes it, an unknown value selects the first tab, the tab label reaches the breadcrumbs. See them fail
- [ ] T018 [US2] `src/app/session/session.service.ts`: `SessionUser.tenantName: string | null`; update `src/app/session/testing/` fixtures
- [ ] T019 [US2] `src/app/navigation.ts`: one definition per entry per data-model.md "Navigation entry", used by `shell/shell.ts` and `home/home.ts`; `app.routes.ts` gets `data.breadcrumb`
- [ ] T020 [US2] `src/app/layout/breadcrumb.service.ts` and `src/app/layout/breadcrumbs.ts`
- [ ] T021 [US2] `src/app/layout/page-header.ts` (not yet used by pages, except Home)
- [ ] T022 [US2] `src/app/layout/app-footer.ts`; `package.json` version `0.33.0`; `tsconfig` allows the JSON import
- [ ] T023 [US2] `src/app/shell/shell.ts`: title "Backoffice – {shop}", breadcrumbs under the top bar, footer under the content, icons in the menu, `menu` icon button at handset width
- [ ] T024 [US2] `src/app/access/access-page.ts`: tab in `?service=`, label to `BreadcrumbService`
- [ ] T025 [US2] `src/app/home/home.ts`: page header and area cards. T017 green
- [ ] T026 [US2] Update e2e specs that read the toolbar title, the menu or Home's text (`tests/e2e/specs/backoffice-*.spec.ts`, `access.spec.ts`)

---

## Phase 7 — PR 07 `07-pages-people` (UI) [US1, US3]

**Goal**: Users, Access, Tenants, sign-in and "unavailable" on cards, with page headers, icons and the button rules (research.md R9).

**Independent test**: each of these pages has its filters on one card and its list on another, the main action filled in the title row, icons on actions; every dialog's fields are outlined and its main button filled.

- [ ] T027 [P] [US3] Tests first, in each page's spec (`users/users-page.spec.ts`, `access/access-page.spec.ts`, `access/staff-roles-list.spec.ts`, `tenants/tenants-page.spec.ts`): the page header holds the main action; filters and list are in separate `mat-card`s; empty, error and loading messages are inside the list card; action buttons carry their icons from research.md R9 and icon-only buttons have an `aria-label` and tooltip. See them fail
- [ ] T028 [US3] `src/app/users/users-page.ts` and `users/add-staff-dialog.ts`
- [ ] T029 [US3] `src/app/access/access-page.ts`, `access/staff-roles-list.ts`, `access/person-roles-dialog.ts`
- [ ] T030 [US3] `src/app/tenants/tenants-page.ts` and `tenants/create-tenant-dialog.ts`
- [ ] T031 [US1] `src/app/confirm-dialog.ts` (destructive action in the error color), `sign-in/sign-in.ts`, `unavailable/unavailable.ts`. T027 green
- [ ] T032 [US3] Update e2e selectors these pages changed, without changing what the specs check

---

## Phase 8 — PR 08 `08-pages-catalog` (UI) [US1, US3]

**Goal**: Products, Warehouses, Stock and Currencies the same way as phase 7.

**Independent test**: as phase 7, for these pages and their dialogs.

- [ ] T033 [P] [US3] Tests first in `products/products-page.spec.ts`, `warehouses/warehouses-page.spec.ts`, `stock/stock-page.spec.ts`, `currencies/currencies-page.spec.ts`, as T027. See them fail
- [ ] T034 [US3] `src/app/products/products-page.ts` and `products/product-dialog.ts`
- [ ] T035 [US3] `src/app/warehouses/warehouses-page.ts` and `warehouses/warehouse-dialog.ts`
- [ ] T036 [US3] `src/app/stock/stock-page.ts`, `stock/receive-dialog.ts`, `stock/adjust-dialog.ts`, `stock/stock-history.ts`
- [ ] T037 [US3] `src/app/currencies/currencies-page.ts` and `currencies/add-currency-dialog.ts`. T033 green
- [ ] T038 [US3] Update e2e selectors these pages changed, without changing what the specs check

---

## Phase 9 — PR 09 `09-visual-checks` (test) [US5]

**Goal**: the look cannot drift silently (research.md R10).

**Independent test**: switching one field back to `fill` makes the check fail and name the page.

- [ ] T039 [US5] `tests/e2e/package.json` and lock file: `@axe-core/playwright` 4.14.1, exact
- [ ] T040 [US5] `scripts/e2e.ps1`: `-UpdateSnapshots` passes `--update-snapshots` to the Playwright run; the default run never updates
- [ ] T041 [US5] `tests/e2e/specs/design-system.spec.ts`: a tenant with fixed names, fixed clock, no animations, masks for generated values; pictures of sign-in, Home, Users, Access with the roles dialog open, Products and Stock in light and dark; `color-contrast` with axe on Home, Users and the Access dialog for every palette in both modes. Take the pictures with `-UpdateSnapshots` and commit them in `tests/e2e/specs/design-system.spec.ts-snapshots/`
- [ ] T042 [US5] Prove the guard: switch the field default to `fill` locally, run `./scripts/e2e.ps1`, see the check fail, revert (not committed)
- [ ] T043 Docs commit: README "Tests" mentions `-UpdateSnapshots`; README's backoffice line mentions the theme menu; `research.md` gets a "Findings" section; mark T001–T043 done

---

## Dependencies

- Phases run in order 1 → 9, each after the previous pull request merges.
- Phase 6 needs 2 and 3 for the shop name (without them the top bar shows "Backoffice", which is still correct). Phases 7 and 8 need 4 and 6. Phase 9 needs all of them, because it pictures the finished pages.

## Parallel opportunities

- Test files marked [P] within a phase.
- Phases 2 and 3 touch different services from phases 4 and 5 and could be built side by side, but they merge in order.

## Implementation strategy

- **MVP**: phases 1–6. After phase 6 every page has Material controls, the frame with the shop's name and breadcrumbs, and the theme menu (US1, US2, US4).
- **Then**: phases 7 and 8 put every page on cards (US3), and phase 9 locks the look in (US5).
