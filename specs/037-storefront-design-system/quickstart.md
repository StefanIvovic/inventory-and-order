# Quickstart: Storefront design system

How to prove the feature works. Test commands are in the README under "Tests". Tests never touch the dev stack.

## Every UI pull request (02–07)

Storefront lint, unit tests and build in the Node image:

```powershell
$node = (Select-String -Path deploy/versions.env -Pattern '^NODE_IMAGE=(.+)$').Matches[0].Groups[1].Value
docker run --rm -e CI=true -v "${PWD}/src/web/storefront:/app" -w /app $node sh -c "npm ci --no-audit --no-fund && npx ng lint && npx ng test --no-watch --no-progress && npx ng build"
```

The build stays under the 500 kB first-load warning. Then `./scripts/e2e.ps1` passes, including `storefront-catalog.spec.ts`, `storefront-register.spec.ts` and the backoffice's `design-system.spec.ts` with its current pictures.

## Foundation and theme (02, 03)

- Every field on the catalog is outlined; text is Roboto; the search button shows the Material search icon.
- The theme menu offers Light, Dark, System and eight colors; a choice survives a reload and sign-out, and is not shared with the backoffice.

## Frame (04)

- Signed in as a demo customer, the top bar shows "Demo Shop"; as a visitor it shows `demo`.
- Home shows the Home crumb; Products shows Home › Products; Account shows Home › Account.
- The footer shows the shop's name, `Version 0.37.0` and the copyright.
- At 390 px wide, Products sits behind the menu button and the account button is an icon.

## Table and pages (05, 06)

- The copied table tests pass in the storefront.
- In the catalog: typing sends nothing until Enter; 10/25/50 rows per page; range with total; Previous and Next; a search that matches nothing shows "No products match this search." and Clear filters.
- A product page shows Home › Products › {name}, the name as title, and price, SKU and description on a card.
- Home shows a welcome card with Sign in to a visitor, and Products and Account cards to a customer.

## Visual checks (07)

`./scripts/e2e.ps1` passes `storefront-design.spec.ts`. After an intended change to the storefront's look, `./scripts/e2e.ps1 -UpdateSnapshots` takes new pictures, which are committed with the change.

## By hand on the dev stack

After `./scripts/dev.ps1 up` rebuilds it, open http://localhost:8080/shop/demo/ and sign in as a customer of the demo shop (register one, or use the credentials in `deploy/dev.env`). Dev demo products have no stock, so receive some in the backoffice first to see rows in the catalog.
