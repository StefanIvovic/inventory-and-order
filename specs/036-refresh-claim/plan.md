# Implementation Plan: Refresh token claim table

**Branch**: `036-refresh-claim/01-spec` | **Date**: 2026-12-13 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/036-refresh-claim/spec.md`

## Summary

Identity's token endpoint makes sure only one of several concurrent refresh requests carrying the same token goes on. Today it does that by marking OpenIddict's own token row as redeemed. A deterministic probe showed two consequences (research R1):
- ordinary refreshes succeed only because OpenIddict redeems a stale tracked copy of that row;
- a late duplicate makes every request fail.

This feature moves the claim into a table Identity owns, `refresh_claims`, written with one `INSERT … ON CONFLICT DO NOTHING`. OpenIddict's rows are left to OpenIddict. Old claims are removed by the next claim. Deterministic tests, which hold a request at named points in OpenIddict's pipeline, replace the timing-based `ConcurrentRefreshSucceedsExactlyOnce`.

## Technical Context

**Language/Version**: C# on .NET 10 (SDK pinned in `global.json`)

**Primary Dependencies**:
- OpenIddict 7.10.1: server, EF Core stores, ASP.NET Core host.
- EF Core 10 with Npgsql.
- Wolverine, untouched here.

**Storage**: PostgreSQL, Identity's database. New table `refresh_claims`.

**Testing**:
- xUnit v3 on Microsoft Testing Platform, with Testcontainers PostgreSQL and RabbitMQ.
- Run through `./scripts/test.ps1 -Suite Identity` in the pinned SDK image.
- End-to-end through `./scripts/e2e.ps1`.

**Target Platform**: Linux containers (Identity image)

**Project Type**: web service (Identity) in the monorepo

**Performance Goals**: one extra indexed `DELETE` and one `INSERT` per refresh, replacing one `UPDATE`. Refreshes happen at most every 15 minutes per session.

**Constraints**:
- No change to OpenIddict settings: reuse leeway `null`, 12-hour refresh lifetime.
- No change to the gateway, or to responses for clients.
- Strict replay protection is kept.

**Scale/Scope**:
- One table, one store class, one endpoint change, one test helper.
- About 8 flow tests and 4 store tests.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Check |
|---|---|
| I. Independently deployable services | Pass. Identity only; no contract, message or other service changes. |
| II. Shared code via packages | Pass. Nothing shared is added. |
| III. Handlers hold logic | Pass under its stated exception. The token endpoint is one of Identity's OpenID Connect protocol endpoints, which use the framework's sign-in APIs directly. The claim is authentication only, with no business rule. The store lives beside the endpoint in `Identity.Api/Connect/`. |
| IV. Transactional consistency | Pass. No handler or message is involved. The claim deliberately commits on its own, before the winner continues, so other requests see it (research R3). OpenIddict's own writes keep their behaviour. |
| V. Multi-tenancy | Pass. Claims are keyed by a globally unique token id and belong to no tenant, like OpenIddict's own rows. The entity is not tenant-owned, so it carries no `TenantId` and no filter applies. |
| VI. Authorization | Pass. No route is added or changed. The token endpoint stays on the protocol allow-list, and the no-roles route test is unaffected. |
| VII. Tests isolated | Pass. Testcontainers per test app and `e2e-test` for end-to-end. The dev stack is only rebuilt with `up` for the manual check. |
| VIII. Docker | Pass. Tests, migrations and e2e run in pinned images. |
| IX. No comments / X. No attribution | Pass. Applied to code, commits and PRs. |
| Background work (Wolverine scheduled messages only) | Pass. No background work is added: expired claims are removed inside the claim step (research R4). |
| Persistence (EF Core + PostgreSQL) | Pass. The entity is mapped in `IdentityDbContext`; the migration is EF Core. One statement is SQL through `ExecuteSqlInterpolatedAsync`, because EF Core has no insert-or-ignore. |
| Workflow: PRs by kind, generated code as its own commit | Pass. Spec PR, table PR (migration as its own commit), switch PR, findings PR (research R8). PR 02 is one database change: the table, its migration and the store that is the table's only access code. It adds no route, no handler and no caller. The switch is PR 03. |

No violations, so Complexity Tracking stays empty.

**Re-check after Phase 1**: data model, contract and quickstart introduce nothing beyond the above. Pass.

## Project Structure

### Documentation (this feature)

```text
specs/036-refresh-claim/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── token-refresh.md
├── checklists/
│   └── requirements.md
└── tasks.md
```

### Source Code (repository root)

```text
src/services/identity/
├── Identity.Api/
│   ├── Connect/
│   │   ├── ConnectEndpoints.cs          # PR 03: claim through RefreshClaims; old ExecuteUpdate removed
│   │   └── RefreshClaims.cs             # PR 02: TryClaimAsync, Lifetime
│   ├── Persistence/
│   │   ├── RefreshClaim.cs              # PR 02: entity
│   │   ├── IdentityDbContext.cs         # PR 02: mapping refresh_claims, index
│   │   └── Migrations/<ts>_RefreshClaims.cs (+ Designer, snapshot)   # PR 02, own commit
│   └── Program.cs                       # PR 02: RefreshClaims registered, lifetime from RefreshClaims.Lifetime
└── Identity.Tests/
    ├── Connect/RefreshClaimsTests.cs    # PR 02: store tests
    └── Flow/
        ├── RefreshPausePoint.cs         # PR 03: hold a request at a named OpenIddict point
        ├── RefreshTests.cs              # PR 03: ConcurrentRefreshSucceedsExactlyOnce replaced by the deterministic tests
        └── RefreshProbeTests.cs         # untracked probe, deleted in PR 03

specs/012-identity-authentication/research.md   # PR 01: concurrent-refresh note corrected
```

**Structure Decision**:
- The store sits in `Identity.Api/Connect/`, next to the endpoint that uses it (principle III exception). The entity and mapping sit in `Persistence/` with the other Identity tables.
- Flow tests stay in `Identity.Tests/Flow/` with the existing refresh tests. Store tests go in a new `Identity.Tests/Connect/` folder.

## Complexity Tracking

None.
