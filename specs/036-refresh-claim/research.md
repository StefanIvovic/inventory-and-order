# Research: Refresh token claim table

## R1. What the probe proved (2026-12-13)

An uncommitted deterministic probe ran in the Identity test host:

- **Test file:** `Identity.Tests/Flow/RefreshProbeTests.cs`.
- **Pause point:** an OpenIddict `ProcessSignInContext` handler. The test checked at runtime that it sits between `ValidateSignInDemand` and `RedeemTokenEntry`.
- **Captured:** OpenIddict log events, EF commands and the token and authorization rows at each step.

The full Identity suite passed with it (274/274).

**Race (winner A held after its claim, late duplicate C):**

| Step | Observed |
|---|---|
| A's claim | `UPDATE openiddict_tokens … WHERE "Status" = 'valid'`, 1 row |
| A at pause | Tracked token entity says `valid` with concurrency token `1d8d0b2d`. The database row says `redeemed` with the same concurrency token |
| C | OpenIddict's `ValidateTokenEntry` sees `redeemed` and the reuse leeway is `null`, so it revokes the authorization (6164, 6304). It then revokes all 4 tokens and writes a new concurrency token `1134d65b` (6228). Response 400 `invalid_grant` (ID2012) |
| A released | `RedeemTokenEntry` → `TryRedeemAsync`: the update matches 0 rows, so `6169 ConcurrencyException <- DbUpdateConcurrencyException`. A's own revocation attempts also match 0 rows (6305, 6228 with count 0). 6002, then 400 `invalid_grant` |

**Single refresh, no race:**

| Variant | Observed |
|---|---|
| As today | The tracked entity says `valid` and the row says `redeemed`. `TryRedeemAsync` succeeds (6168) because the claim never changed the concurrency token. 200 |
| Tracked entity reloaded first | `RedeemTokenEntry` sees `redeemed`, treats it as reuse and revokes the authorization and 4 tokens (6304, 6228). 400 |

**Conclusion:** ordinary refreshes succeed only because OpenIddict redeems a stale tracked copy. A late duplicate makes every request fail, which is why `ConcurrentRefreshSucceedsExactlyOnce` fails at random, on master too (CI run 49040449582).

## R2. Where the claim lives

**Decision:** a table owned by Identity, `refresh_claims`, keyed by the OpenIddict token id:
- `INSERT … ON CONFLICT DO NOTHING`; one row inserted means this request won.
- OpenIddict's rows are never written by Identity code.

**Rationale:**
- The claim and OpenIddict's token lifecycle answer different questions. The claim decides "which of the requests that passed the check goes on". OpenIddict's status decides "has this token been redeemed".
- Keeping them apart removes the stale-state dependency. OpenIddict then redeems a row that only it changes, so a reload or an upgrade cannot break ordinary refreshes.
- It also widens the quiet window. A duplicate that arrives after the winner's claim but before its redemption still finds the token `valid` in OpenIddict, reaches our claim, loses, and gets a quiet `invalid_grant`. Today it revokes the sign-in.

**Alternatives rejected:**
- *Keep the update on `openiddict_tokens` and add a guard test.* This leaves correctness tied to EF tracking. The owner rejected it.
- *Claim through `IOpenIddictTokenManager.TryRedeemAsync` in the endpoint.* The tracked entity would then say `redeemed`, so OpenIddict's own `RedeemTokenEntry` would treat the winner as reuse, because the leeway is `null`.
- *Set a reuse leeway.* The owner chose strict replay protection. It would also let a late reuse inside the leeway through.
- *PostgreSQL advisory lock held until redemption.* The lock is tied to one connection for the whole request, which conflicts with pooling. It only serializes requests and does not decide a winner.
- *Insert through EF and catch the unique violation.* The failed entity stays tracked in the scoped context, and a later `SaveChanges` in the same request would retry it.

## R3. Writing the claim

**Decision:**
```sql
INSERT INTO refresh_claims ("TokenId", "ClaimedAt") VALUES (@id, @now) ON CONFLICT DO NOTHING
```
It runs through `Database.ExecuteSqlInterpolatedAsync` with parameters, outside any transaction, so it commits before the winner continues and other requests see it at once. One affected row means this request won.

**Rationale:** EF Core 10 has no insert-or-ignore. The statement touches only Identity's own table, so it cannot leave stale tracked state behind.

## R4. Removing old claims

**Decision:** each claim first runs
```sql
DELETE FROM refresh_claims WHERE "ClaimedAt" < @cutoff
```
in the same request. `@cutoff` is now minus the refresh token lifetime (12 hours). An index on `"ClaimedAt"` keeps this cheap.

**Rationale:**
- A claim only matters while its token could still be used, and a refresh token lives 12 hours.
- Identity has no scheduled work today. The constitution's background mechanism, Wolverine scheduled messages, would need a self-rescheduling message that also avoids starting a second chain on every restart. That is more machinery than one indexed delete.
- The table cannot grow without bound: every new row first removes the expired ones.

**Alternatives rejected:** a Wolverine scheduled message every hour (above); a hosted timer (against the constitution's background-work rule); keeping rows forever (FR-006).

**Spec impact:** the spec's assumption of an hourly timer is replaced by "removed when a later claim runs". SC-005 is restated to match.

## R5. Retention and failed winners

A winner that fails after claiming keeps its claim, so that token cannot be refreshed again within its lifetime. That matches today's behaviour, where the status update also used up the token. Claims could expire sooner, but that would let a token whose winner failed be refreshed again. That is a behaviour change nobody asked for.

## R6. Deterministic pause points for tests

Tests hold one request at a named point with an OpenIddict handler added through `IdentityApp.StartAsync(testServices:)`. The test sends the other request, waits for it to finish, then releases the held one. There are no timing assumptions.

| Point | Handler | State at the point |
|---|---|---|
| Checked, not claimed | `ProcessAuthenticationContext`, ordered last | OpenIddict row `valid`; no `refresh_claims` row for the token |
| Claimed, not redeemed | `ProcessSignInContext`, order `RedeemTokenEntry.Descriptor.Order - 1` | `refresh_claims` row for the token exists; OpenIddict row still `valid` |
| Redeemed, not answered | `ProcessSignInContext`, order `RedeemTokenEntry.Descriptor.Order + 1` | OpenIddict row `redeemed` |

Each test asserts the state at its point from the database. That way a wrong ordering fails the test instead of silently testing something else. The first point's placement relies on the passthrough endpoint reusing the authentication result OpenIddict stored on the transaction. Its database assertion is how that gets checked.

## R7. Tests replacing `ConcurrentRefreshSucceedsExactlyOnce`

| Test | Today | After |
|---|---|---|
| A single refresh rotates tokens (existing) | pass | pass |
| Several refreshes in a row each rotate | pass | pass |
| Refresh succeeds when the token is reloaded before redemption | **fail** (revokes, 400) | pass |
| A request held after the check loses to a winner that completes; nothing revoked | pass (quiet reject) | pass |
| A duplicate between the winner's claim and redemption is quietly rejected; the winner succeeds | **fail**: at the pause point the token row is already `redeemed`, written by today's claim (FR-001). Without that check, both requests get 400 and the sign-in is revoked (R1) | pass |
| A duplicate after the winner redeemed revokes the sign-in | pass | pass |
| Sequential reuse revokes the chain (existing) | pass | pass |
| Claims older than the lifetime are removed by the next claim | n/a | pass |

The two failing rows are the failing tests that come first in PR 03.

## R8. Pull requests

| # | Branch | Content |
|---|---|---|
| 01 | `036-refresh-claim/01-spec` | spec, plan, research, data model, contract, quickstart, tasks; correction of `specs/012-identity-authentication/research.md` (concurrent refresh) |
| 02 | `036-refresh-claim/02-claims-table` | `RefreshClaim` entity and mapping, migration `RefreshClaims` (own commit), `RefreshClaims` store with its tests; nothing calls it yet |
| 03 | `036-refresh-claim/03-claim-switch` | failing tests first, then the token endpoint claims through the store; the old update and `ConcurrentRefreshSucceedsExactlyOnce` go; the probe file is deleted |
| 04 | `036-refresh-claim/04-findings` | results (suite runs), tasks marked done |

Each PR passes every check CI runs for it, locally in the pinned SDK image, before it is pushed.

## Findings (2026-12-13)

### Results

| Check | Result |
|---|---|
| Store tests (PR 02, T003) | failed to compile before the store existed; 4 of 4 pass after |
| New refresh tests against today's claim (T012) | exactly the two R7 tests fail, for the reasons R7 gives: the reload test got 400 instead of 200; the claim-to-redemption test found the token `redeemed` instead of `valid`. The other 8 pass |
| Refresh and store tests after the switch (T013) | 13 of 13 pass |
| Identity suite, 10 runs in a row (T016, SC-004) | 279 of 279 each. Durations: 09:02, 07:20, 06:25, 06:10, 06:07, 05:58, 06:21, 06:10, 05:59, 06:15 |
| Identity suite on PR 02 | 275 of 275 |
| `./scripts/e2e.ps1` | 17 of 17 on PR 02 and on PR 03; nothing left behind |
| Codegen check, image and package pins, compose config, Identity smoke start, topology | pass on PR 02 and PR 03 |
| CI on #124 and #125 | build, e2e and smoke pass on both |

### Dev stack (quickstart PR 03 steps 4–6)

- The dev database has migration `20261213145508_RefreshClaims`; `refresh_claims` was empty before any refresh.
- A session whose access token had expired was refreshed on the first page load: one claim row, one new refresh token.
- After 16 more minutes signed in, opening Users and Stock refreshed the session again with a 200. Afterwards: 2 claim rows, the used refresh token `redeemed`, the newest `valid`, nothing revoked, no errors in the Identity log.

### Differences from R1–R8

- R4: the store removes expired claims with an EF `ExecuteDeleteAsync` on the same condition, not a raw `DELETE`. The SQL and the index are the same.
- R8 and T014: the probe file was never committed. It was moved out of the repository before the PR 02 runs, so local runs match CI, instead of being deleted in PR 03.
- T006: the model snapshot's version stamp moved from 10.0.15 to 10.0.16, the EF version in `Directory.Packages.props`.
- T007 and T015: Wolverine code did not change, so there is no generated-code commit.
- `ConcurrentRefreshSucceedsExactlyOnce` was removed in its own commit after the switch.
