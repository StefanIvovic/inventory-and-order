# Quickstart: Messaging Topology

## Prerequisites

- **Feed**: the BuildingBlocks 0.6.0 packages are packed into `artifacts/packages` (`./scripts/pack.ps1`).
- **Docker**: Docker is running. The dev stack can stay up; it is never reset.

## 1. Unit and integration tests

```pwsh
dotnet test src/building-blocks/BuildingBlocks.slnx
dotnet test src/services/identity/Identity.slnx
dotnet test src/services/product/Product.slnx
```

Expected: everything passes, including these:

**BuildingBlocks**:
- routing through `<service>.events` with exact keys;
- refusing types without an identity, or with another service's prefix;
- a queue declared before the publisher keeps the message;
- an unknown message goes to the dead-letter queue.

**Identity**: the contracts identities test.

## 2. Dev stack

```pwsh
./scripts/dev.ps1 up -Profile infra,apps
./scripts/check-topology.ps1
```

Expected:
- `rabbitmq-topology` has exited 0, and the services started after it;
- the check prints "Topology matches";
- in the management UI (`http://localhost:15672`), `identity.events` is a topic exchange.

The old `Identity.Contracts.*` exchanges are still listed but unused. They go away at the reset after 026.

## 3. Re-running the step changes nothing

```pwsh
docker compose -f deploy/compose.yaml run --rm rabbitmq-topology
./scripts/check-topology.ps1
```

Expected: exit 0, "Topology matches", and the dev user can still sign in to the management UI.

## 4. Drift is caught

To try it locally, temporarily remove the `identity.events` entry from `deploy/infra/rabbitmq/topology.json`, then run `./scripts/check-topology.ps1`. Expected: it fails with `identity.events: not in topology.json`. Then restore the file.

## 5. Feed restore for contracts

```pwsh
./scripts/restore-feed.ps1 -Service identity
```

Expected: unchanged behaviour, because Identity pins no contracts package.

To try the contracts path, write a props file that pins `Identity.Contracts` 0.1.0, then restore it into an empty feed:

```pwsh
./scripts/restore-feed.ps1 -Service identity -PackagesProps <tmp>/Directory.Packages.props -Feed <tmp>/feed
```

Expected: `Identity.Contracts.0.1.0.nupkg` is in `<tmp>/feed`. Pinning 9.9.9 instead fails, naming `identity-contracts/v9.9.9`. CI runs both cases in the `building-blocks` workflow, and Product uses this path for real in 026.

## 6. End to end

```pwsh
./scripts/e2e.ps1
```

Expected: the topology check passes inside `e2e-test`, all Playwright specs pass, and the cleanup check is clean.
