# Tasks: Storefront design system, the same as the backoffice

**Input**: Design documents from `specs/037-storefront-design-system/`

**Prerequisites**: plan.md (pull request table), spec.md, research.md, data-model.md, quickstart.md

**Tests**: Included. Write each test first and see it fail. Storefront unit tests run in the Node image (README "Tests"), never on the host; e2e only through `./scripts/e2e.ps1`.

**Global rules**:
- Each phase below is **one pull request** on its own branch `037-storefront-design-system/NN-step` from `master`. Start a phase only after the previous one is merged.
- A pull request holds one kind of change.
- Before opening each pull request: rebuild; run the storefront lint, unit tests and build in the Node image, and `./scripts/e2e.ps1`. Note the first-load bundle size against research.md R7.
- Copied files stay the same as the backoffice's except for the differences research.md R1 allows.
- No comments (SCSS, HTML and the boot script included); no attribution; page behavior unchanged (FR-024); searches on Enter or the button only; the backoffice untouched (FR-026).
- Storefront paths are relative to `src/web/storefront/`; backoffice paths to `src/web/backoffice/`.

---

## Phase 1 — PR 01 `01-spec` (docs)

- [x] T001 Commit spec.md, plan.md, research.md, data-model.md, quickstart.md, checklists/ and tasks.md in `specs/037-storefront-design-system/`, docs only, and open the pull request

---

## Phase 2 — PR 02 `02-material-foundation` (UI) [US1]

**Goal**: the backoffice's controls in the storefront: outlined fields, Roboto, Material Symbols, one type and spacing scale (research.md R2).

**Independent test**: the catalog's search box is outlined; text is in Roboto; the search button shows the icon; the page makes no requests to outside hosts.

- [ ] T002 [US1] Tests first: `src/app/app.config.spec.ts` (new): the icon registry's default font set class is `material-symbols-outlined`; `src/app/app.routes.spec.ts` (new): the shop route provides the form field default `outline` with dynamic subscript. See them fail
- [ ] T003 [US1] `package.json` and `package-lock.json` (installed in the Node image): `@fontsource/roboto` 5.3.1 and `@material-symbols/font-400` 0.51.0, exact versions; `angular.json` styles list as the backoffice's
- [ ] T004 [US1] `src/styles.scss`: the backoffice's base (Roboto typography, `color-scheme`, spacing variables, content width, `filters-card`, `list-card`, `filters`, `paging`, `state`, `danger`), without the palettes yet
- [ ] T005 [US1] `src/app/app.config.ts`: `materialDefaults` initializer for the icon font set; `src/app/app.routes.ts`: `MAT_FORM_FIELD_DEFAULT_OPTIONS` on the shop route. T002 green
- [ ] T006 [US1] `src/app/catalog/catalog-page.ts`: `<mat-icon>search</mat-icon>` in place of the hand-drawn SVG; its test checks the icon

---

## Phase 3 — PR 03 `03-theme` (UI) [US5]

**Goal**: Light, Dark, System and eight colors, saved per browser under `storefront.theme`, applied before the first paint (research.md R3).

**Independent test**: pick Dark and Green, reload: both stay and the first paint is dark and green; the backoffice's choice is unaffected.

- [ ] T007 [P] [US5] Copy `src/app/theme/palettes.ts`, `theme.service.ts`, `theme-menu.ts` and their specs from the backoffice; key `storefront.theme`; the service spec checks the key. See the specs fail before the files exist
- [ ] T008 [US5] `public/theme-boot.js` (copied, key `storefront.theme`) and its `<script src>` in `src/index.html`
- [ ] T009 [US5] `src/styles.scss`: `color-scheme: light dark` on `html` and the eight `[data-palette]` rules, as the backoffice's
- [ ] T010 [US5] `src/app/frame/frame.ts`: `app-theme-menu` in the top bar; frame spec checks it

---

## Phase 4 — PR 04 `04-frame` (UI) [US2]

**Goal**: the frame: top bar with the shop's name, phone menu, breadcrumbs, title row component and footer (research.md R4).

**Independent test**: as a customer the top bar shows the shop's name, as a visitor the slug; every page has breadcrumbs and the footer; at phone width Products is behind the menu button.

- [ ] T011 [US2] Tests first: `src/app/frame/frame.spec.ts`: title is `tenantName` signed in and the slug as a visitor; Products link with icon; account button and menu; Sign in for visitors; breadcrumbs and footer present; handset layout. `src/app/layout/breadcrumbs.spec.ts`: Home on Home and unknown addresses; Home › Products; Home › Account; Home › Products › {name} from `BreadcrumbService`. `src/app/layout/app-footer.spec.ts`: shop name, version, copyright. `src/app/layout/page-header.spec.ts` copied. See them fail
- [ ] T012 [US2] `src/app/session/session.service.ts`: `tenantName: string | null` on `SessionUser`; the harness's customer has one
- [ ] T013 [US2] `src/app/navigation.ts` (new): Home, Products, Account entries with icons and descriptions, paths relative to the shop
- [ ] T014 [US2] `src/app/layout/`: `breadcrumb.service.ts`, `page-header.ts` copied; `breadcrumbs.ts` copied with the trail from `navigation.ts` under the shop's slug; `app-footer.ts` with the shop's name. `package.json` version `0.37.0`
- [ ] T015 [US2] `src/app/frame/frame.ts`: the backoffice shell's toolbar, banners, page width and footer layout, without the side menu; T011 green
- [ ] T016 [US2] `src/app/shop-not-found/shop-not-found.ts`: centered outlined card

---

## Phase 5 — PR 05 `05-data-table` (UI) [US3]

**Goal**: the backoffice's shared table in the storefront, with its tests (research.md R1, R5).

**Independent test**: the copied table and pager tests pass in the storefront.

- [ ] T017 [US3] Copy `src/app/data-table/` (`column.ts`, `data-source.ts`, `list-params.ts`, `keyset-pager.ts`, `data-table.ts` and their specs) from the backoffice unchanged; all green

---

## Phase 6 — PR 06 `06-pages` (UI) [US3, US4]

**Goal**: the catalog on the shared table; Home, product page, Account and sign-in prompts on cards with page headers.

**Independent test**: quickstart.md "Table and pages".

- [ ] T018 [US3] Tests first: `catalog-api.spec.ts`: `load` sends `size`, `q`, `after`, `includeTotal` through `listParams`. `catalog-page.spec.ts`: page header "Products"; the table's search label, columns, link to the product, texts; sign-in prompt card for visitors. See them fail
- [ ] T019 [US3] `src/app/catalog/catalog-api.ts`: `DataSource` `load`; `src/app/catalog/catalog-page.ts` on `app-data-table`, its own paging removed. T018 green
- [ ] T020 [US4] Tests first, then code: `product-page.ts` with page header (product name), Back to products, details card, states inside the card, crumb set through `BreadcrumbService` and cleared on leave
- [ ] T021 [US4] Tests first, then code: `home/home.ts` (new spec): visitor welcome card with Sign in; customer area cards from `navigation.ts`; `account/account.ts` on a card with page header
- [ ] T022 [US3] `./scripts/e2e.ps1`: `storefront-catalog.spec.ts` passes, updated only where it checks text the frame replaces

---

## Phase 7 — PR 07 `07-visual-checks` (test) [US6]

**Goal**: the storefront's look cannot drift silently (research.md R6).

**Independent test**: switching the catalog's search field to `fill` fails the picture.

- [ ] T023 [US6] `tests/e2e/specs/storefront-design.spec.ts`: own shop, product with stock, customer; pictures of Home (visitor and signed in), Products, product page and Account in light and dark; contrast of every palette on Home, Products and the product page
- [ ] T024 [US6] `./scripts/e2e.ps1 -UpdateSnapshots` to take the pictures in the container; commit them; then `./scripts/e2e.ps1` passes without the switch
- [ ] T025 [US6] Guard: switch the catalog's fields to `fill` locally and see the picture fail; revert, not committed
- [ ] T026 README: storefront theme menu in the address table, storefront screenshots in "Tests" (docs commit)

---

## Phase 8 — PR 08 `08-findings` (docs)

- [ ] T027 Findings in research.md (bundle sizes, differences from the backoffice, anything that changed from the decisions); mark tasks done

---

## Dependencies

- Phases run in order 1 → 8, each after the previous pull request merges.
- Phase 6 needs 2–5. Phase 7 needs all of them, because it pictures the finished pages.

## Parallel opportunities

- Test files marked [P] within a phase.

## Implementation strategy

- **MVP**: phases 1–4. After phase 4 every storefront page has the controls, the theme and the frame with the shop's name (US1, US2, US5).
- **Then**: phases 5 and 6 bring the catalog onto the shared table and the pages onto cards (US3, US4), and phase 7 locks the look in (US6).
