# Implementation Plan: Storefront design system, the same as the backoffice

**Branch**: `037-storefront-design-system/NN-step`, one per pull request | **Date**: 2026-12-19 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/037-storefront-design-system/spec.md`

## Summary

The storefront takes the backoffice's approved design. That covers the backoffice's 033 look:
- outlined fields
- Roboto and Material Symbols served by the app
- top bar, breadcrumbs, title row and footer
- data on cards
- a theme menu with Light, Dark, System and the eight preset colors, saved per browser

It also covers the backoffice's 035 shared table in the catalog.

- **How it is shared** (research R1): the storefront gets copies of the backoffice's design files, unchanged except for names that must differ (storage key, app name). This keeps each app building on its own, as today.
- **Controls**: the same font and icon packages, and outlined fields by default on the shop's routes (R2).
- **Theme**: the same theme service, menu and first-paint script, under the key `storefront.theme` (R3).
- **Frame**: a top bar with the shop's name (`tenantName` from the signed-in user, otherwise the slug), breadcrumbs, the page header and the footer (R4).
- **Catalog**: the shared table with a `DataSource` over the existing catalog route (R5).
- **Checks**: layout checks of the key storefront pages and a contrast check of every palette, in the e2e container, with no committed pictures (R6, owner decision 2026-12-19).
- **Delivery**: 8 pull requests, listed below.

No server, database, event, topology, permission, role, route or BuildingBlocks changes.

## Technical Context

**Language/Version**: TypeScript with Angular 22.3 in the storefront

**Primary Dependencies**: Angular Material 22.3 (adds `mat-icon`, `mat-card`, `mat-tooltip` to the storefront); new in the storefront: `@fontsource/roboto` 5.3.1 and `@material-symbols/font-400` 0.51.0, the versions the backoffice uses

**Storage**: the browser's `localStorage` (one key, `storefront.theme`); no database change

**Testing**: Vitest in the Node image; Playwright layout checks and axe contrast in the `e2e-test` project

**Target Platform**: browsers through the gateway; Linux containers

**Project Type**: change to the storefront SPA only

**Performance Goals**: no flash of the wrong mode at load; the storefront's first load stays under its 500 kB budget warning (R7)

**Constraints**: constitution, I–X; Content Security Policy `default-src 'self'`, `font-src 'self'` (no inline script, no outside fonts); one kind of change per pull request; page behavior unchanged (FR-024); the backoffice untouched (FR-026)

**Scale/Scope**: 1 theme service, 1 boot script, 3 frame components (breadcrumbs, page header, footer), 1 table component, 5 storefront views restyled (Home, catalog, product, account, shop not found), 1 e2e spec

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable | ✅ | The storefront stays its own image and build; no service is called that isn't called today |
| II. Shared code via packages | ✅ | The principle covers .NET code shared between services. The two SPAs share no code today; R1 keeps them separate and records a shared web package as a follow-up |
| III. Handlers hold logic | ✅ | No server code |
| IV. Transactions and messaging | ✅ | Nothing is written or sent |
| V. Multi-tenancy | ✅ | The shop's name is the signed-in user's own tenant's, as returned by the gateway since 033 |
| VI. Authorization | ✅ | No route, permission or flag changes; the catalog keeps calling its customer route |
| VII. Tests isolated | ✅ | Unit tests in the Node image; screenshots and contrast run in `e2e-test` |
| VIII. Docker | ✅ | No image change; the pictures are taken in the existing Playwright image |
| IX, X | ✅ | No comments (SCSS and the boot script included), no attribution |
| Lookups and seed data | ✅ | Theme modes and palettes are display settings, not data stored or exposed by a service |
| Delivery | ✅ | 8 pull requests below, each one kind of change |

**Gate: PASS.** **Post-design re-check**: PASS.

## Pull requests

Each row is one branch `037-storefront-design-system/NN-step` from `master` and one pull request.

| # | Branch step | Kind | Content |
|---|---|---|---|
| 01 | `01-spec` | docs | spec, plan, research, data model, quickstart, tasks |
| 02 | `02-material-foundation` | UI | Roboto and Material Symbols served locally, outlined fields by default, type and spacing scale, shared card and table classes, the search icon from the icon set |
| 03 | `03-theme` | UI | Light, Dark, System and eight palettes, saved per browser, applied before first paint; theme menu in the top bar |
| 04 | `04-frame` | UI | top bar with the shop's name and icons, phone menu, breadcrumbs, page header component, footer with version, "shop doesn't exist" on a card |
| 05 | `05-data-table` | UI | the shared table, its pager and parameters, with their tests, not used by a page yet |
| 06 | `06-pages` | UI | Home cards, catalog on the shared table, product page and Account on cards with page headers, sign-in prompts on cards |
| 07 | `07-visual-checks` | test | storefront layout checks and contrast of every palette, no pictures; README |
| 08 | `08-findings` | docs | findings in research, tasks marked done |

Rows go in order. Every pull request leaves every page working; until row 06 the pages keep their old layout inside the new frame.

## Project Structure

### Documentation (this feature)

```text
specs/037-storefront-design-system/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── checklists/requirements.md
└── tasks.md
```

### Source Code (repository root)

```text
src/web/storefront/
├── angular.json                 fonts and icons in styles (02)
├── package.json                 font packages (02), version 0.37.0 (04)
├── public/theme-boot.js         first-paint theme (03)
├── src/index.html               boot script (03)
├── src/styles.scss              Roboto, spacing, card and table classes (02), palettes (03)
└── src/app/
    ├── app.config.ts            icon font set (02)
    ├── app.routes.ts            outlined fields on the shop route (02)
    ├── theme/                   palettes, ThemeService, ThemeMenu (03)
    ├── layout/                  Breadcrumbs, BreadcrumbService, PageHeader, AppFooter (04)
    ├── frame/frame.ts           top bar, breadcrumbs, footer (03, 04)
    ├── shop-not-found/          card (04)
    ├── data-table/              DataTable, columns, DataSource, KeysetPager, listParams (05)
    ├── home/home.ts             area cards, visitor welcome card (06)
    ├── catalog/                 catalog on the table, product page on a card (06)
    └── account/account.ts       card (06)

tests/e2e/specs/
└── storefront-design.spec.ts    layout and contrast (07)
```

**Structure Decision**: storefront only. The backoffice keeps its files as they are; the storefront's copies sit in the same folders under the same names.

## Complexity Tracking

None.
