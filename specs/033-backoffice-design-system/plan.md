# Implementation Plan: Backoffice design system on Material 3

**Branch**: `033-backoffice-design-system/NN-step`, one per pull request | **Date**: 2026-12-12 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/033-backoffice-design-system/spec.md`

## Summary

One Material 3 look for the backoffice: outlined fields, Roboto and Material Symbols served by the app, a frame on every page (top bar with the shop's name, side menu with icons, breadcrumbs, title row, footer), data on cards, and a theme menu with Light, Dark, System and eight preset colors saved per browser.

- **Why it looks wrong today** (research R1): the components are already Angular Material 22, but with the filled field default, the system font, no icons and a fixed light theme.
- **Controls**: outlined fields by one default (R2); fonts and icons from npm packages, so no outside requests (R3).
- **Theme**: `light-dark()` colors switched by `color-scheme`, palettes by a `data-palette` attribute, a boot script before the app starts (R4–R6).
- **Shop name**: Identity adds `tenant_name` to the identity token, the gateway returns `tenantName` with the signed-in user (R7, [contract](contracts/session-and-theme.md)). This is the only server change.
- **Frame and pages**: one navigation definition for menu, breadcrumbs and Home; a page header component; cards and one spacing scale (R8, R9).
- **Checks**: screenshots of key pages in light and dark, and a contrast check of every palette, in the e2e container (R10).
- **Delivery**: 9 pull requests, listed below.

No database, event, topology, permission, role, route or BuildingBlocks changes.

## Technical Context

**Language/Version**: TypeScript with Angular 22.3 in the backoffice; C# 14 / .NET 10 in Identity and the gateway

**Primary Dependencies**: Angular Material 22.3 (adds `mat-icon`, `mat-card`, `mat-tooltip` to the pages); new in the backoffice: `@fontsource/roboto` 5.3.1, `@material-symbols/font-400` 0.51.0; new in e2e: `@axe-core/playwright` 4.14.1

**Storage**: the browser's `localStorage` (one key); no database change

**Testing**: Vitest in the Node image; xUnit v3 (Identity token claims, gateway user response); Playwright screenshots and axe contrast in the `e2e-test` project

**Target Platform**: browsers through the gateway; Linux containers

**Project Type**: change to the backoffice, one claim in Identity, one field in the gateway

**Performance Goals**: no flash of the wrong mode at load; the initial JavaScript bundle grows by at most 30 kB (R11); the icon font (495 kB) is loaded once and cached

**Constraints**: constitution v1.10.1, I–X; Content Security Policy `default-src 'self'`, `font-src 'self'` (no inline script, no outside fonts); one kind of change per pull request; page behavior unchanged (FR-025)

**Scale/Scope**: 1 claim, 1 response field, 1 theme service, 1 boot script, 1 navigation definition, 3 frame components (breadcrumbs, page header, footer), 8 pages and 11 dialogs restyled, 1 e2e spec

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable | ✅ | Each part of a screen still calls only its own service. The shop name comes from Identity, the owner of shops, through the session the backoffice already loads; no service calls another |
| II. Shared code via packages | ✅ | No package change. The claim name is a constant in Identity and a literal in the gateway, like `tenant_id` today |
| III. Handlers hold logic | ✅ | The claim is added in Identity's protocol code (`PrincipalFactory`), which the exception in III covers; it holds no business rule |
| IV. Transactions and messaging | ✅ | Nothing is written or sent |
| V. Multi-tenancy | ✅ | The name is the signed-in user's own tenant's, read by the user's `TenantId` |
| VI. Authorization | ✅ | Access tokens keep `sub`, `tenant_id` and `user_type` only; `tenant_name` goes to the identity token. No route, permission or flag changes; the UI keeps showing controls from the same flags |
| VII. Tests isolated | ✅ | Testcontainers; screenshots and contrast run in `e2e-test` |
| VIII. Docker | ✅ | No image change; the pictures are taken in the existing Playwright image |
| IX, X | ✅ | No comments (SCSS and the boot script included), no attribution |
| Lookups and seed data | ✅ | Theme modes and palettes are display settings in the UI, not data stored or exposed by a service |
| Delivery | ✅ | 9 pull requests below, each one kind of change |

**Gate: PASS.** **Post-design re-check**: PASS.

## Pull requests

Each row is one branch `033-backoffice-design-system/NN-step` from `master` and one pull request.

| # | Branch step | Kind | Content |
|---|---|---|---|
| 01 | `01-spec` | docs | spec, plan, research, data model, contract, quickstart, tasks |
| 02 | `02-identity-tenant-name` | sign-in | `tenant_name` in Identity's identity token |
| 03 | `03-gateway-tenant-name` | session | `tenantName` in the gateway's signed-in user |
| 04 | `04-material-foundation` | UI | Roboto and Material Symbols served locally, outlined fields by default, type scale, spacing scale |
| 05 | `05-theme` | UI | Light, Dark, System and eight palettes, saved per browser, applied before first paint; theme menu in the top bar |
| 06 | `06-frame` | UI | top bar with the shop name, menu icons, breadcrumbs, page header component, footer with version, Access tab in the address, Home cards |
| 07 | `07-pages-people` | UI | Users, Access, Tenants, sign-in and "unavailable" on cards with page headers, icons and button rules, with their dialogs |
| 08 | `08-pages-catalog` | UI | Products, Warehouses, Stock and Currencies the same way, with their dialogs |
| 09 | `09-visual-checks` | test | screenshots in light and dark, contrast of every palette, `-UpdateSnapshots`; README and findings as a docs commit |

Rows go in order. Every pull request leaves every page working; until row 08 some pages keep the old layout inside the new frame.

## Project Structure

### Documentation

```text
specs/033-backoffice-design-system/
├── spec.md, plan.md, research.md, data-model.md, quickstart.md
├── contracts/session-and-theme.md
├── checklists/requirements.md
└── tasks.md
```

### Source Code

```text
src/services/Identity/Identity.Api/Protocol/PrincipalFactory.cs     tenant_name claim
src/services/Identity/Identity.Tests/Flow/IdentityTokenClaimsTests.cs
src/gateway/Gateway.Api/Bff/BffEndpoints.cs                          tenantName
src/gateway/Gateway.Tests/SignInTests.cs, StorefrontSignInTests.cs
src/web/backoffice/
├── package.json                       fonts, icons, version 0.33.0
├── public/theme-boot.js               mode and palette before the app starts
├── src/index.html                     loads theme-boot.js
├── src/styles.scss                    theme with color-scheme, palettes, spacing, fonts
└── src/app/
    ├── app.config.ts                  outlined field default, icon font set
    ├── app.routes.ts                  breadcrumb and icon data
    ├── navigation.ts                  one definition for menu, breadcrumbs, Home
    ├── theme/{palettes.ts, theme.service.ts, theme-menu.ts}
    ├── layout/{breadcrumbs.ts, breadcrumb.service.ts, page-header.ts, app-footer.ts}
    ├── shell/shell.ts                 top bar, breadcrumbs, footer
    ├── home/home.ts                   cards
    └── <page>/                        cards, page header, icons
tests/e2e/specs/design-system.spec.ts (+ design-system.spec.ts-snapshots/)
scripts/e2e.ps1                        -UpdateSnapshots
```

**Structure Decision**: the theme and frame pieces get their own folders (`theme/`, `layout/`), because they belong to no page and no service. The storefront is untouched.

## Complexity Tracking

No deviations.
