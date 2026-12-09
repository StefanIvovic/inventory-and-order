# Quickstart: Inventory

Validation once all pull requests of the feature are merged. Commands and demo credentials are in `README.md` ("Tests") and `deploy/dev.env`.

## Automated

1. Inventory: `dotnet test src/services/inventory/Inventory.slnx` in the pinned SDK container. Covers the no-roles route test, roles, warehouses, ledger concurrency (R2), idempotent receipts (R3), event ordering (R4), the list plan test (R8) and the contracts tests.
2. Product: its test suite, including the version on events and the in-stock catalog.
3. Backoffice and storefront unit tests in the Node image.
4. `./scripts/e2e.ps1`: the inventory spec and the updated storefront catalog spec, in the throwaway `e2e-test` project, followed by the cleanup check.
5. `scripts/codegen.ps1 -Service inventory -Check`, `scripts/check-topology.ps1`, and the image-pin, package-pin and analyzer checks.

## By hand on the dev stack (after the one-off reset, with the owner's approval)

1. Sign in to the backoffice as the demo admin. Warehouses: create `MAIN` and `NORTH`.
2. Products: add a product with 5 units in `MAIN` from the add-product dialog.
3. Stock: the row shows 5; its history has one "received" entry.
4. Storefront, as a registered customer: the product is listed. Receiving stock is meant to take under 30 seconds from opening Stock (SC-004); check it here by hand.
5. Stock: adjust −5 as "damaged". Within 5 seconds the storefront no longer lists it.
6. Stock: receive 1 unit into `MAIN` with **Receive stock**. Warehouses: deactivating `MAIN` is refused while it holds stock (on hand above 0); deactivating `NORTH` works.
