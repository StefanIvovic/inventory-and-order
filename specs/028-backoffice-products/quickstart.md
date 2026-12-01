# Quickstart: Backoffice Products and Currencies Pages

## Unit tests (Node image)

As in README "Tests": run the backoffice's Vitest suite in the `NODE_IMAGE` container. Expected: every spec passes, including the new page, dialog and API specs.

## Build

The backoffice production build must pass with the initial bundle under the 500 kB warning.

## End to end

```pwsh
./scripts/e2e.ps1
```

Expected: every spec passes, including `backoffice-products.spec.ts`, with "Topology matches." and a clean cleanup check.

## Dev stack (by hand, for the owner)

```pwsh
./scripts/dev.ps1 up -Profile infra,apps
```

Open `http://localhost:8080/backoffice/` as the demo admin from `deploy/dev.env`. Products and Currencies appear in the navigation. The automated checks only read the dev stack; creating data there is for the owner to do by hand.
