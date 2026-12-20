# Research: Storefront design system, the same as the backoffice

The owner approved the backoffice design on 2026-12-19 and asked for the storefront to be the same. Each decision below starts from what 033 and 035 decided for the backoffice; only what differs for the storefront is argued here.

## R1. Sharing the design between the two apps

- **Decision**: copy the backoffice's design files into the storefront under the same folder and file names. Only these differences are allowed:
  - the storage key (`storefront.theme`);
  - the app name in the footer and the title (the shop's name);
  - the storefront's own navigation.

  The copied files are: palettes, theme service and menu, boot script, breadcrumbs service, page header, footer, data table with its columns, data source, pager and parameters, and the shared parts of `styles.scss`. Their unit tests are copied with them.
- **Rationale**:
  - Each SPA is built on its own today: its own `package.json`, its own Docker build context (`src/web/<app>`) and its own CI workflow that runs on that folder only.
  - A shared package would mean a third npm package, a wider build context for both images, and both workflows running on it. That is build and CI work, not the "same look" the owner asked for.
  - The copies are small, about 700 lines with tests.
- **Keeping them the same**: the storefront e2e screenshots (R6) and the copied unit tests hold the storefront to the backoffice's behavior. Findings record any difference.
- **Follow-up**: a shared web package (`src/web/shared`), once a third app (Order's pages) or a change to the copied files makes the copying cost more than the package.
- **Alternatives**:
  - an npm workspace with a shared library (rejected for now: build-context and CI changes in both apps);
  - a path alias into the backoffice's folder (rejected: the storefront's Docker build could not see it, and the backoffice would become a dependency of the storefront).

## R2. Controls, typeface and icons

- **Decision**: as in 033 R2 and R3.
  - `@fontsource/roboto` 5.3.1 (400, 500, 700; latin and latin-ext) and `@material-symbols/font-400` 0.51.0 (outlined), listed in `angular.json` styles.
  - `MatIconRegistry.setDefaultFontSetClass('material-symbols-outlined')` in `app.config.ts`.
  - `MAT_FORM_FIELD_DEFAULT_OPTIONS` with `appearance: 'outline'` and `subscriptSizing: 'dynamic'`, provided on the shop route rather than in `app.config.ts`. 033 found that providing it at the root pulls the form field into the first load.
  - The hand-drawn search icon becomes `<mat-icon>search</mat-icon>`.
- **Type scale and spacing**: the backoffice's `styles.scss` as it is: Roboto in `mat.theme` typography, `--space-1` to `--space-6`, `--content-width` 1280 px, and the classes `filters-card`, `list-card`, `filters`, `paging`, `state`, `danger`.

## R3. Theme

- **Decision**: as in 033 R4–R6.
  - `color-scheme` on `<html>` chooses the mode.
  - `data-palette` chooses one of the same eight palettes, with azure as the default.
  - `public/theme-boot.js` applies the stored choice before the app starts. The Content Security Policy has no inline scripts, and the storefront's is the same as the backoffice's.
- **Key**: `storefront.theme`, so a choice in one app does not change the other (spec edge case). Both apps are served from the same origin, so a shared key would link them.
- **Menu**: the same `app-theme-menu` in the top bar.

## R4. Frame

- **Top bar**, as the backoffice's toolbar:
  - **Shop's name**: the signed-in user's `tenantName` (returned by the gateway since 033), otherwise the slug. It is shown as a link to Home, with an ellipsis and the full name as `title`.
  - **Products**: a text button with the `storefront` icon.
  - **Theme menu**.
  - **Account**: for a signed-in customer, the account button ("Account menu", showing the email) with Account and Sign out; for a visitor, a filled Sign in button.
  - **Phone width** (CDK `Breakpoints.Handset`, as in the backoffice): the Products link moves into a `menu` icon button, and the account button becomes an `account_circle` icon button.
- **Breadcrumbs**:
  - The backoffice's component, with the trail taken from the storefront's own navigation. Home is `/{slug}`; Products and Account are its children.
  - A product page adds its name through `BreadcrumbService.tab`, the way Access adds its tab.
  - An address that matches no page shows Home.
- **Page header**: the backoffice's `app-page-header`.
- **Footer**: the shop's name, the version from `package.json` (set to `0.37.0` here) and "© {year} Inventory and Order".
- **Messages**: the sign-in failure, "having trouble" and "sign-in unavailable" banners keep their texts and actions, under the top bar, in the error container colors.
- **Shop doesn't exist**: a centered outlined card, as the backoffice's "unavailable" screen.
- **Not added**: no side menu (two areas fit in the top bar), no loading bar under the top bar (the storefront has no loading service today, and FR-024 keeps behavior unchanged).

## R5. Catalog on the shared table

- **Decision**:
  - `CatalogApi` becomes a `DataSource<{}, CatalogItem>`. `load(request)` builds its parameters with the copied `listParams`. The background option is ignored, because the storefront has no loading interceptor.
  - The catalog page has a page header "Products" and an `app-data-table` with:
    - `noun="products"`, search label "Search products", `searchMaxLength` 200;
    - empty text "No products match this search.", none text "No products yet.";
    - columns SKU, Name (a link to the product) and Price.
- **Behavior**: everything in FR-012 comes from the table.
- **Changes from today**:
  - The empty-search button reads "Clear filters", as in the backoffice.
  - "Products could not be loaded." keeps its text, through the table's derived error message.
  - A request refused with 403 shows "You don't have access to products." instead of the general error.
- **Sign-in**: the "Sign in to see the products." prompt stays outside the table, on a card, as the backoffice keeps its page-availability check outside.

## R6. Visual and contrast checks

- **Owner decision (2026-12-19)**: no screenshot pictures are committed unless the owner asks. The storefront's checks therefore use no pictures.
- **Decision**: a new `storefront-design.spec.ts`.
  - The spec creates its own shop ("Window Shop") as the platform admin, and a product with a fixed SKU and name. The shop's admin creates a warehouse and receives stock, so the product shows. A customer then registers in that shop.
  - **Layout checks**: on Home (visitor and signed in), Products, the product page and Account:
    - the top bar names the shop (the slug for a visitor);
    - breadcrumbs and footer are present;
    - content sits on cards;
    - the search field is outlined;
    - the body is in Roboto and icons are in Material Symbols;
    - no request leaves the gateway's host.
  - **Contrast**: axe `color-contrast` on those pages, for every palette in both modes.
- **Guard**: switching the fields to `fill` fails the outlined check.

## R7. Bundle size

- **Budget**: the storefront's first load must stay under its 500 kB warning.
- **What adds to it**: fonts are separate files. The table, cards and form field load with the catalog route (lazy). The toolbar's menu, tooltip and icon modules are in the first load.
- **Measuring**: in each UI pull request, with the result recorded in findings.

## Findings

What building it showed, where it differs from the decisions above:

- **Copies (R1)**: these files are byte-for-byte the backoffice's:
  - `theme/palettes.ts`, `theme/theme-menu.ts` and their specs;
  - `layout/breadcrumb.service.ts`, `layout/page-header.ts` and its spec;
  - all of `data-table/` with its specs;
  - `testing/text.ts`, `testing/table-view.ts`.

  The only differences are the ones R1 allows:
  - the theme key (`theme.service.ts`, `public/theme-boot.js`);
  - the footer, which takes the shop's name as an input;
  - breadcrumbs from the storefront's own navigation, with the product's name as the last crumb;
  - `styles.scss` without the backoffice's dialog rule (the storefront has no dialogs).
- **Outlined fields (R2)**: providing the form-field default on the shop route pulled the form field into the first load (+112 kB), as 033 found for the backoffice. The shop's routes now load lazily from `shop.routes.ts`, as the backoffice's `pages.routes.ts` does, which brought it back to +17 kB.
- **Bundle (R7)**: the first load went:
  - 474 kB on master;
  - 492 kB after the fonts and icon registry;
  - 550 kB after the theme (main +24 kB; palette rules +34 kB raw, about 2 kB gzipped);
  - 565 kB after the frame;
  - 565 kB after the table, which loads with the catalog route;
  - 570 kB after the pages (128.5 kB gzipped).

  That is over the storefront's 500 kB warning and under its 1 MB error, the same cost the backoffice took in 033. **Open for the owner**: raise the warning the way 034 did for the backoffice, or trim the first load (for example, defer the theme menu).
- **Two Sign in buttons**: Home's welcome card and the sign-in prompts have their own filled Sign in, next to the one in the top bar. The storefront's e2e specs (`storefront-catalog`, `storefront-register`, `storefront-theme`, `inventory`) now click the top bar's.
- **Catalog states (R5)**: a 403 from the catalog route now reads "You don't have access to products." (the table's no-access state) instead of the general error, and the empty-search button reads Clear filters.
- **Product page**: the title row reads "Product" until the product has loaded, then the product's name. Back to products sits in the title row for every state once signed in.
- **Account**: the title row keeps "Your account"; the card shows the shop's name rather than its address name.
- **Checks without pictures (R6)**: the owner decided on 2026-12-19 that no screenshots are committed, so `storefront-design.spec.ts` checks layout and contrast instead.
  - All eight colors pass contrast in both modes on Home (visitor and signed in), Products, the product page and Account.
  - Guard: with fields switched to `fill`, only the outlined check failed, naming the field. Reverted, not committed.
- **JSON import**: the storefront's `tsconfig.json` gained `resolveJsonModule`, as the backoffice's has, so the footer can read the version (now `0.37.0`).
- **Follow-up**: a shared web package for the copied files (R1), when Order's pages arrive or a copied file has to change.
