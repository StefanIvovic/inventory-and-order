# Research: Backoffice design system on Material 3

## R1. Why the backoffice does not look like Material Design today

- **Findings** (`src/web/backoffice/src/styles.scss` and the components, 2026-12-12):
  - Form fields use Angular Material's default appearance, `fill`: the gray box in the owner's screenshot. `outline` was never set.
  - The theme sets `plain-family` and `brand-family` to `system-ui`, which is Segoe UI on Windows, so every control looks like Windows.
  - No icon font is loaded and no `mat-icon` is used.
  - `color-scheme: light` is fixed: there is no dark theme and no color choice.
  - There is no page frame beyond a toolbar and the side menu; lists and forms sit directly on the page background. Only the sign-in and "unavailable" screens use `mat-card`.
- **Conclusion**: the components are already Angular Material 22, the Material 3 version. The fix is configuration and layout, not another component library.

## R2. Outlined fields everywhere

- **Decision**: provide `MAT_FORM_FIELD_DEFAULT_OPTIONS` with `appearance: 'outline'` and `subscriptSizing: 'dynamic'` once in `app.config.ts`. No template sets `appearance`.
- **Rationale**: one setting covers every field, dropdown and search box, including ones added later (FR-001). `dynamic` subscript removes the reserved hint space under fields that have no hint or error, which is part of what looks loose today.
- **Guard**: a unit test reads the provider; the visual checks (R10) catch a field switched back.
- **Alternative**: `appearance="outline"` on every field (rejected: easy to forget on the next field).

## R3. Typeface and icons, served by the backoffice itself

- **Decision**:
  - Roboto from `@fontsource/roboto` 5.3.1 (OFL-1.1), weights 400, 500 and 700, `latin` and `latin-ext` subsets (the latter for names such as Ivović). About 22 KB per weight and subset.
  - Material Symbols Outlined from `@material-symbols/font-400` 0.51.0 (Apache-2.0), the outlined file only: 495 KB, loaded once and cached by the browser.
  - `MatIconRegistry.setDefaultFontSetClass('material-symbols-outlined')`, so `<mat-icon>name</mat-icon>` uses it.
  - The theme's `plain-family` and `brand-family` become `Roboto, sans-serif`.
- **Rationale**: the backoffice's Content Security Policy is `font-src 'self'`, and FR-003 forbids requests to outside services, so Google Fonts links are not possible. Both packages ship the font files, which the build copies into the app.
- **Alternatives**:
  - The full `material-symbols` package (rejected: it also ships the rounded and sharp styles, which are not used).
  - SVG icons per name from `@material-symbols/svg-400` (rejected: 7,898 files, 31 MB in the package, and every icon must be registered by hand; the ligature font keeps templates to `<mat-icon>add</mat-icon>`).
  - Variable Roboto (rejected: three static weights are smaller and enough for the type scale).

## R4. Light, dark and System

- **Decision**: build the theme with `theme-type: color-scheme`. Angular Material then writes every color as `light-dark(light, dark)`, so the mode is chosen by the `color-scheme` property on `<html>`: `light`, `dark`, or `light dark` for System.
- **Rationale**: one stylesheet holds both modes; switching is one property, with no reload and no second theme bundle. System follows the computer's setting live, which the browser does for `light dark` (FR-022).

## R5. Preset colors

- **Decision**: eight of Angular Material's ready-made palettes: azure (default, as today), blue, cyan, green, violet, magenta, rose and orange. Each becomes a `html[data-palette="<name>"]` rule that includes only the color part of `mat.theme` with that palette as primary; the default rule stays on `html`.
- **Names and order**: the backoffice keeps the list of palette codes with their display names in one file (`theme/palettes.ts`) matching the SCSS rules. These are display settings, not business data, so the "UI holds no lists" rule does not apply (FR-026).
- **Contrast**: the e2e contrast check (R10) runs every palette in both modes; a palette that fails is dropped from the list rather than patched.
- **Alternatives**: a free color picker generating palettes in the browser (rejected: Material's generated palettes need a build step, and free colors cannot be checked for contrast in advance); yellow, chartreuse, spring green (rejected: weakest contrast as a primary color on light surfaces).

## R6. Saving the choice and applying it before the first paint

- **Decision**:
  - One `localStorage` key, `backoffice.theme`, holding `{ "mode": "light" | "dark" | "system", "palette": "<code>" }`.
  - A small classic script, `public/theme-boot.js`, loaded from `<head>` in `index.html` before the app, reads the key and sets `color-scheme` and `data-palette` on `<html>`. It never throws: if storage is blocked or the value is unknown, it leaves the defaults.
  - `ThemeService` (signals) reads the same key, applies changes, and writes them back.
- **Rationale**: the Content Security Policy has no `script-src` exception, so an inline script is not allowed; a same-origin file is (`default-src 'self'`). Running before Angular starts prevents a flash of the other mode (FR-020).
- **Alternatives**: applying the theme in `APP_INITIALIZER` (rejected: the page paints once with the default first); a cookie (rejected: sent to the server for no reason).

## R7. The shop's name

- **Decision** (owner, option A):
  - Identity's `PrincipalFactory` adds a `tenant_name` claim, read from the user's tenant, for every user with a tenant. Its destination is the identity token only, never the access token.
  - The gateway's `GET /bff/backoffice/user` (and the storefront's, which shares the code) returns `tenantName` from that claim, `null` when absent.
  - The backoffice reads it from the session it already loads.
- **Rationale**: no extra call on page load, and Product, Inventory and later services never see it. Principle VI lists what access tokens carry; the identity token is the gateway's own.
- **Freshness**: shops cannot be renamed today. The gateway keeps the claims it got at sign-in, so a later rename would show after the next sign-in. Sessions from before the change show "Backoffice" alone until the next sign-in.
- **Customers**: they get the claim too, because they have a tenant. The storefront can use it when its design system comes; nothing reads it there yet.
- **Alternatives**: a new Identity route (rejected by the owner: one more call and route); the slug (not available either, and less readable).

## R8. Frame, breadcrumbs and title row

- **Decision**:
  - The shell keeps the top bar and side menu and adds breadcrumbs under the top bar and a footer at the bottom of the content.
  - Each route gets `data: { breadcrumb: '<name>', icon: '<icon>' }`; one definition per entry feeds the menu, the breadcrumbs and the Home cards, so the three cannot disagree.
  - Breadcrumbs: Home, then the route's entry, then a tab label when the page sets one. Access sets its tab label through a small `BreadcrumbService` signal.
  - Access keeps its tab in the address as a query parameter, `?service=inventory` (lower-case label). An unknown value selects the first tab.
  - A `PageHeader` component (`<app-page-header title="Users">` with projected actions) gives every page the same title row; each page adopts it in the page pull requests.
  - The footer shows "Backoffice", the version from `package.json` (imported at build), and "© {year} Inventory and Order". This feature sets the version to `0.33.0`; release versioning comes with the deployment phase.
- **Phone width**: the existing handset breakpoint already switches the menu to "over"; the top bar's Menu text button becomes a `menu` icon button, and the shop name gets an ellipsis with the full name as `title`.

## R9. Cards and spacing

- **Decision**:
  - Each list page: one `mat-card appearance="outlined"` for search and filters, one for the table and paging. Empty, loading and error messages move inside the table card.
  - One spacing scale in `styles.scss` as CSS variables (`--space-1` 4px up to `--space-6` 32px); pages use only these.
  - One content width: max 1280 px, centered, with `--space-5` page margins.
  - Buttons: the main action is `matButton="filled"` in the title row; secondary actions `matButton="outlined"` or text; destructive actions use the error color through the button's `color` token override in one shared class.
  - Icons on actions: add, search, edit, block (disable), admin_panel_settings (roles), download (receive), tune (adjust), history, chevron_left/chevron_right (paging), refresh (try again).
- **Scope guard**: no new table component. Tables stay as they are inside the cards; the shared table feature comes next.

## R10. Visual and contrast checks

- **Decision**:
  - Playwright `toHaveScreenshot` in the existing e2e container, so fonts and rendering are the same locally and in CI (Linux). Pictures live next to the spec, committed.
  - Stable pictures: a dedicated tenant with fixed names created by the spec, `page.clock` fixed to one date (footer year), animations disabled, and `mask` over values that differ per run (generated emails and ids).
  - Pages: sign-in, Home, Users, Access with the roles dialog open, Products, Stock; light and dark with the default color.
  - Contrast: `@axe-core/playwright` 4.14.1 (MPL-2.0) with only the `color-contrast` rule, on Home, Users and the Access dialog, for every palette in both modes.
  - `scripts/e2e.ps1 -UpdateSnapshots` passes `--update-snapshots` to Playwright, so new pictures are taken in the same container; they are committed in the pull request that changes the look.
- **Tolerance**: `maxDiffPixelRatio: 0.01`, to absorb anti-aliasing only.
- **Alternatives**: pictures taken on the host (rejected: fonts differ between Windows and the Linux CI).

## R11. Bundle size

- The initial bundle is already over its 500 kB budget (656 kB, a known warning). Fonts are separate files, not JavaScript, so they do not count. `MatIconModule`, `MatCardModule` and `MatTooltipModule` add a little; the build warning stays as it is and is not worsened beyond 30 kB, measured in each UI pull request.

## Findings

What building it showed, where it differs from the decisions above:

- **Outlined fields (R2, T009)**: providing `MAT_FORM_FIELD_DEFAULT_OPTIONS` in `app.config.ts` pulled the form field into the first load (+102 kB). It is provided on the lazily loaded route that holds every page instead (`pages.routes.ts`), together with CDK `Dialog` and `MatDialog`, so dialogs opened from a page inherit it. Dialogs opened from the root still close with the root `closeAll`.
- **Breadcrumbs (T019)**: the trail comes from `navigation.ts` by the first segment of the address, not from `data.breadcrumb` on the routes, so menu, Home cards and breadcrumbs share one list. Access adds its tab through `BreadcrumbService`.
- **Palette keys (R5)**: the palette map in `styles.scss` needs quoted keys; unquoted, Sass reads `cyan` and `magenta` as colors and emits `aqua` and `fuchsia`.
- **Theme before the first paint (R6)**: the content security policy has no inline scripts, so the stored choice is applied by `public/theme-boot.js`, loaded in `<head>`.
- **Bundle (R11)**: the first load went 656 → 662 kB (fonts and icon registry), → 728 kB (theme: palette rules and the tooltip and menu modules; +7.9 kB gzipped), → 732 kB (frame), → 734 kB (pages). The theme step went past the 30 kB per pull request this section set; the budget warning stays.
- **Dialogs and the sign-in and unavailable screens (T028–T031, T034–T037)**: they were already Material dialogs and cards and get outlined fields from the route, so they kept their templates. Changed: the confirmation dialog (error color for destructive actions) and the receive dialog's search icon. The shared lookup field moved from inline SVG and `×` to Material Symbols.
- **Destructive actions**: Disable, Archive, Deactivate and Remove are text buttons in the error color, and their confirmations are filled buttons in the error color.
- **Visual check tolerance (R10)**: none. Switching the fields to `fill` changed 2,228 of 1,024,000 pixels (0.2 %), which `maxDiffPixelRatio: 0.01` would have let through. Both sides are rendered in the same container, so the comparison is exact.
- **Visual check data (R10)**: each run creates its own tenant named "Look Shop", so the pictures do not depend on what other specs created; the account button, emails, dates and dialog titles are masked, and dialogs are pictured on their own. Tests are independent, so a failing picture does not skip the contrast check.
- **Guard (T042)**: with fields switched to `fill` and a light gray range text on Users, both pictures failed and the contrast check named the text in every light palette. Reverted, not committed.

