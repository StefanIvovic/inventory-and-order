# Quickstart: One Access page for roles in every service

## Automated

- Services: `dotnet test` in `src/services/{identity,product,inventory}` (README "Tests"). `StaffListTests` and `UserRolesTests` cover [the contract](contracts/role-routes.md), `StaffListPlanTests` covers index use, and `NoRolesRouteTests` covers the new routes.
- Backoffice: the unit tests in the Node image (README "Tests"). `access-page.spec.ts` includes a made-up fourth service.
- End to end: `./scripts/e2e.ps1`. `access.spec.ts` covers SC-001 and SC-005.

## By hand on the dev stack

1. As the demo admin, add a staff user on **Users**.
2. Open **Access**. There are three tabs. On Inventory, search for the start of the new email and press Enter.
3. Click **Roles**. Give the person Product's Viewer and Inventory's Operator. Close: the Inventory tab shows Operator.
4. Sign in as that person in another browser. Products opens without Add product. In Stock, **Receive stock** works. Access says they have no access.
5. As the admin, open your own roles and try to remove Inventory's Manager: it is refused, with the reason, and stays on.
6. Give the person Inventory's Manager. Signed in as them, Access now shows only Inventory.
7. `docker stop inventory-and-order-product-api-1`, then reload Access as the admin: Product says it is unavailable, and the others work. Start it again with `docker start inventory-and-order-product-api-1` and press **Try again**.
