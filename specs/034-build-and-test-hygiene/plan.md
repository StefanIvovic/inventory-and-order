# Implementation Plan: Build and test housekeeping

**Branch**: `034-build-and-test-hygiene/NN-step`, one per pull request | **Date**: 2026-12-12 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/034-build-and-test-hygiene/spec.md`

## Summary

Two developer-facing fixes, no change to services, APIs or what users see.

- **Backoffice first download** (research R1–R3): the signed-in frame (top bar, side menu, theme menu, breadcrumbs, footer) loads only once the session is signed in. Measured: 733.98 kB → 497.06 kB (156.73 → 115.22 kB compressed); form, list, menu, tooltip, overlay and dialog code leave the first download. The size limit then moves to just above the real size (warning about 530 kB, error 600 kB).
- **Linux test command** (R4, [contract](contracts/test-command.md)): `scripts/test.ps1` runs the .NET suites in the SDK image pinned in `deploy/versions.env`, the same commands as CI, on a copy of the working tree, and removes everything it started.
- **Delivery**: 4 pull requests (R5).

## Technical Context

**Language/Version**: TypeScript with Angular 22.3 (backoffice); PowerShell 7 (script); .NET 10 SDK 10.0.405 inside the container

**Primary Dependencies**: Angular deferrable views (`@defer`); Docker Desktop; the Alpine `docker-cli` package inside the SDK container (R4)

**Storage**: N/A

**Testing**: Vitest in the Node image (defer placeholder then shell); existing backoffice and e2e suites unchanged; the script is proven by running every suite and the failure paths in quickstart

**Target Platform**: browsers through the gateway; developer machines with Docker Desktop on Windows

**Project Type**: backoffice change and a repository script

**Performance Goals**: first download below 500 kB; a full Linux test run within the sum of the CI jobs' test steps

**Constraints**: constitution v1.10.1; no comments; tests never touch the dev stack; images only from `deploy/versions.env`; e2e screenshots must pass unchanged

**Scale/Scope**: 1 component template, 1 budget, 1 script, 1 README section

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable | ✅ | No service change; screens call the same services |
| II. Shared code via packages | ✅ | The script restores the package feed with the existing `restore-feed.ps1`, as CI does |
| III, IV, V, VI | ✅ | No handler, data, tenant or authorization change |
| VII. Tests isolated | ✅ | The suites keep their Testcontainers (random ports, tmpfs, Ryuk); the runner container is named, removed in `finally`, and `check-test-cleanup.ps1` runs after it; no named volumes; the dev stack is not touched |
| VIII. Docker | ✅ | The SDK image comes from `DOTNET_SDK_IMAGE`; no new image. `docker-cli` is a client package installed in the throwaway container, not an image |
| IX, X | ✅ | No comments, no attribution |
| Delivery | ✅ | 4 pull requests, each one kind of change |

**Gate: PASS.** **Post-design re-check**: PASS.

## Project Structure

### Documentation (this feature)

```text
specs/034-build-and-test-hygiene/
├── spec.md
├── plan.md
├── research.md
├── quickstart.md
├── contracts/test-command.md
├── checklists/requirements.md
└── tasks.md
```

### Source Code (repository root)

```text
src/web/backoffice/
├── angular.json                 # production initial budget (R3)
└── src/app/
    ├── app.ts                   # @defer around the shell (R2)
    └── app.spec.ts              # placeholder, then shell
scripts/test.ps1                 # new (R4)
README.md                        # Tests section
```

**Structure Decision**: no new projects. The script sits next to `e2e.ps1` and `restore-feed.ps1`.

## Pull requests

| # | Branch | Content |
|---|---|---|
| 01 | `034-build-and-test-hygiene/01-spec` | spec, plan, research, contract, quickstart, tasks |
| 02 | `034-build-and-test-hygiene/02-first-download` | failing test, `@defer` shell, measure, new budget |
| 03 | `034-build-and-test-hygiene/03-linux-tests` | README first, then `scripts/test.ps1`; every suite run through it |
| 04 | `034-build-and-test-hygiene/04-findings` | findings in research, tasks marked done |

## Complexity Tracking

None.
