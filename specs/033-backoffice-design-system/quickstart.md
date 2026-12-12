# Quickstart: Backoffice design system on Material 3

## Automated

- Identity: `dotnet test` in `src/services/identity` (README "Tests"). `IdentityTokenClaimsTests` covers `tenant_name` in the identity token and its absence from the access token.
- Gateway: `dotnet test` in `src/gateway`. The signed-in user tests cover `tenantName`.
- Backoffice: the unit tests in the Node image (README "Tests"): theme service, breadcrumbs, page header, footer, shell top bar.
- End to end: `./scripts/e2e.ps1`. `design-system.spec.ts` compares key pages with approved pictures in light and dark and checks contrast for every palette. `./scripts/e2e.ps1 -UpdateSnapshots` retakes the pictures after an intended change.

## By hand on the dev stack

1. Sign out and in again, so the session carries the shop name. Open http://localhost:8080/backoffice/ as the demo admin: the top bar says "Backoffice – Demo Shop". As the `tst` admin it names that shop; as the platform admin it says "Backoffice – Platform".
2. Open Users → Add staff user: the fields are outlined, with no gray fill, in Roboto.
3. Open Access, pick the Inventory tab: the breadcrumbs read Home › Access › Inventory. Reload: Inventory is still selected.
4. Every page shows its title row with the main action, its filters and its list on separate cards, and the footer with "Backoffice", the version and the year.
5. Open the theme menu in the top bar, pick Dark and Green. Reload, sign out and in: still dark and green, with no light flash. Pick System and switch the computer's mode: the backoffice follows.
6. Narrow the window to phone width: the menu opens from the menu icon, and the shop name is shortened.
