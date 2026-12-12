# Contract: `scripts/test.ps1`

## Usage

```powershell
./scripts/test.ps1                     # every suite
./scripts/test.ps1 -Suite Identity     # one suite
```

`-Suite` accepts `All` (default), `BuildingBlocks`, `RepoChecks`, `Identity`, `Product`, `Inventory`, `Gateway`. Any other value stops before anything runs, and the error lists the valid names.

## What each suite runs

Each suite runs the same command as its CI workflow, inside `DOTNET_SDK_IMAGE` from `deploy/versions.env`:

| Suite | Feed restored on the host | Command in the container |
|---|---|---|
| BuildingBlocks | none | `dotnet test --solution src/building-blocks/BuildingBlocks.slnx` |
| RepoChecks | none | `dotnet test --solution tools/RepoChecks.slnx` |
| Identity | `restore-feed.ps1 -Service identity` | `dotnet test --solution src/services/identity/Identity.slnx` |
| Product | `restore-feed.ps1 -Service product` | `dotnet test --solution src/services/product/Product.slnx` |
| Inventory | `restore-feed.ps1 -Service inventory` | `dotnet test --solution src/services/inventory/Inventory.slnx` |
| Gateway | none | `dotnet test --solution src/gateway/Gateway.slnx` |

## Guarantees

- The working copy is mounted read-only and copied inside the container without `.git`, `bin`, `obj` and `src/web`; uncommitted and new files are included. Nothing in the working copy changes, apart from the package feed that `restore-feed.ps1` fills, as it does for CI and for host test runs.
- The runner container is named `iao-tests-<random>` and labelled `iao.test-run`. It is removed when the run ends, also after Ctrl+C. Then `scripts/check-test-cleanup.ps1` runs and must find nothing.
- No dev-stack container, network or volume is used. Tests reach their own Testcontainers through `host.docker.internal`.

## Output and exit code

One line per suite, `PASS <suite> (<duration>)` or `FAIL <suite> (<duration>)`, after that suite's own test output. With `All`, a failing suite does not stop the others. Exit code 0 if every suite passed, otherwise 1.
