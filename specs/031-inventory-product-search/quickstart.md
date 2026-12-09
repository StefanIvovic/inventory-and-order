# Quickstart: Inventory product search

## Automated

- Inventory: `dotnet test` in `src/services/inventory` (see README "Tests"). `ProductSearchTests` cover matching, archived products, paging, tenants, validation and access; `ProductSearchPlanTests` cover index use at 100,000 products; `NoRolesRouteTests` covers the new route.
- Backoffice: the unit tests in the Node image (README "Tests").
- End to end: `./scripts/e2e.ps1`. `inventory-operator.spec.ts` receives stock as a user with only Inventory's Operator role.

## By hand on the dev stack

1. As the demo admin, add a staff user and give them only the Inventory **Operator** role, no Product role.
2. Sign in as that user and open Stock. **Receive stock**: search part of a product's SKU and press Enter. The product is offered.
3. Receive 3 units. The snack confirms, and the Stock list shows them.
4. As the admin, archive that product in Products. As the Operator, search again: it is no longer offered.
5. As the admin, create a new product. As the Operator, search for it straight away: if it is not there yet, the message says it can take a few seconds; searching again finds it.
