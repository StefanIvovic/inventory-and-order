# Quickstart: Product Local Users and Roles

## Prerequisites

- **Feed**: BuildingBlocks 0.7.0 is packed into `artifacts/packages` (`./scripts/pack.ps1`, then check the feed holds 0.7.0).
- **Contracts**: `./scripts/restore-feed.ps1 -Service product` has packed `Identity.Contracts` 0.2.0.
- **Docker**: Docker is running.

## 1. Tests

```pwsh
dotnet test --solution src/building-blocks/BuildingBlocks.slnx
dotnet test --project src/services/identity/Identity.Tests
dotnet test --project src/services/product/Product.Tests
```

Expected: everything passes. Product covers:
- the three handlers, including every order of the three messages and parallel delivery;
- the first-admin grant and permissions for disabled or unknown users;
- assigning and removing roles, `canAssign`, and the no-roles route test with three routes;
- a real broker publish from a minimal `identity` host.

## 2. End to end (fresh stack)

```pwsh
./scripts/e2e.ps1
```

Expected:
- "Topology matches."
- every spec passes, including the demo admin getting 200 from `/api/product/roles` with `canAssign` true;
- the cleanup check is clean.

## 3. The dev stack, after the owner's reset

This runs only when the owner asks for it after merge; it deletes dev data.

```pwsh
./scripts/dev.ps1 reset
./scripts/dev.ps1 up -Profile infra,apps
./scripts/check-topology.ps1
```

Expected: "Topology matches." Then sign in to the backoffice as the demo admin from `deploy/dev.env`: `GET /api/product/roles` returns 200 with `canAssign` true.

Before the reset, the check reports the legacy `Identity.Contracts.*` exchanges and `wolverine-dead-letter-queue`, and nothing else.
