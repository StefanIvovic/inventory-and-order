# Quickstart: Order

Run this on the dev stack after the feature is merged: `./scripts/dev.ps1 up -Profile infra,apps`, with demo credentials from `deploy/dev.env`. The e2e spec `tests/e2e/specs/order.spec.ts` runs the same flow in the `e2e-test` project.

1. **Stock**: in the backoffice, as the demo admin, create a product (for example `MUG-BLUE`, 12.50 EUR) and receive 5 units in a warehouse. Stock shows On hand 5, Reserved 0, Available 5.
2. **Cart**: in the storefront (`/shop/demo/`), register or sign in as a customer and open the product. Add 3 to the cart; the top bar's cart shows 3. A product in another currency is refused with the cart's currency named.
3. **Place**: open Cart and choose Place order. The order page shows `#1001`, first "Waiting for stock", then "Confirmed" within a few seconds. The cart is empty.
4. **Reserved**: in the backoffice, Stock shows On hand 5, Reserved 3, Available 2. An adjustment of −4 is refused because 3 are reserved.
5. **Rejected**: back in the storefront, the product allows at most 2 in the cart. Order 2; it is Confirmed. Available is now 0, and the product leaves the catalog.
6. **Staff**: in the backoffice, Orders lists both orders with the customer's email. Filter by Confirmed and search `1001`. Open it and choose Cancel; it becomes Cancelled, and Stock shows Reserved 2, Available 3. The product is back in the catalog.
7. **Customer**: in the storefront, My orders lists `#1002` and `#1001` with their statuses. Opening `#1001` shows its lines and Cancelled.
8. **Roles**: on Access, the Order tab gives a staff user Viewer. That user sees Orders but no Cancel.
