# Tasks: Refresh token claim table

**Input**: Design documents from `specs/036-refresh-claim/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/token-refresh.md, quickstart.md

**Tests**: Included. Write each test first and see it fail. The Identity suite runs with `./scripts/test.ps1 -Suite Identity`; e2e only through `./scripts/e2e.ps1`. Rebuild before running tests.

**Global rules**:
- Each phase below is **one pull request** on its own branch `036-refresh-claim/NN-step` from `master`, in order. Each starts after the previous one is merged.
- A pull request holds one kind of change. Docs commits come first and separately. A generated migration and regenerated Wolverine code are each their own commit in the same pull request.
- Before pushing, every check CI runs for the pull request passes locally in the pinned images: the Identity suite, `./scripts/codegen.ps1 -Service identity -Check`, `dotnet run --project tools/RepoChecks -- images` and `-- packages`, the Identity container starting healthy with `./scripts/dev.ps1 up` only (CI's `dev.ps1 reset` step is never run locally), and `./scripts/check-test-cleanup.ps1`. Push only after the last local run has finished.
- A storage failure during the claim (500, contracts/token-refresh.md) is accepted without a test.
- No comments; no attribution. `RefreshProbeTests.cs` and scratch files are never committed.
- Service paths are relative to `src/services/identity/`.

---

## Phase 1 — PR 01 `01-spec` (docs)

- [ ] T001 Correct the "Concurrent refresh" bullet under R14 in `specs/012-identity-authentication/research.md` (spec FR-009): before 036, a late duplicate could make the winner's own response fail, not only revoke its new token; point to `specs/036-refresh-claim/research.md` R1
- [ ] T002 Commit spec.md, plan.md, research.md, data-model.md, contracts/, quickstart.md, checklists/ and tasks.md in `specs/036-refresh-claim/` together with T001, docs only, and open the pull request

---

## Phase 2 — PR 02 `02-claims-table` (foundational, [US4])

**Goal**: Identity has its own claims table and a store that records one winner per token and removes old claims. Nothing calls it yet (research.md R2–R5).

**Independent test**: quickstart.md "Claims table PR (02)".

- [ ] T003 [US4] Tests first in new `Identity.Tests/Connect/RefreshClaimsTests.cs`, against one `IdentityApp` with the store resolved from a scope:
  - the first `TryClaimAsync` for a token returns `true`, a second returns `false`;
  - 8 parallel claims for one token, each in its own scope, give exactly one `true`;
  - a different token claims on its own;
  - claims inserted with `ClaimedAt` older than `RefreshClaims.Lifetime` are gone after the next claim, and newer ones stay (spec SC-005).

  See them fail.
- [ ] T004 [US4] Add the entity in new `Identity.Api/Persistence/RefreshClaim.cs`, with fields `RefreshClaim.TokenId` and `RefreshClaim.ClaimedAt` (data-model.md). Map it in `Identity.Api/Persistence/IdentityDbContext.cs`:
  - table `refresh_claims`;
  - key `TokenId`, with no foreign key;
  - index `ix_refresh_claims_claimed_at`.
- [ ] T005 [US4] Add the store in new `Identity.Api/Connect/RefreshClaims.cs`: `TryClaimAsync` and `Lifetime` as data-model.md "RefreshClaims" describes, written with the delete and insert from research.md R3 and R4 through `ExecuteSqlInterpolatedAsync`, with the time taken from `TimeProvider`. In `Identity.Api/Program.cs`, register the store as scoped and change `SetRefreshTokenLifetime` to use `RefreshClaims.Lifetime`. See T003 and the whole suite pass
- [ ] T006 Generate migration `RefreshClaims` in `Identity.Api/Persistence/Migrations/` with `dotnet ef migrations add RefreshClaims`, run in the pinned SDK image with the `dotnet-ef` version matching EF Core in `Directory.Packages.props`, so the snapshot's `ProductVersion` becomes that version. Check that `Up` and `Down` touch only `refresh_claims` and its index. Commit the migration, Designer and snapshot on their own
- [ ] T007 Regenerate Wolverine code with `./scripts/codegen.ps1 -Service identity` and, only if it changed, commit `Identity.Api/Internal/Generated/` on its own. Run every check from the global rules, then push and open the pull request

---

## Phase 3 — PR 03 `03-claim-switch` [US1] [US2] [US3]

**Goal**: The token endpoint claims through `RefreshClaims` and no longer writes OpenIddict's token rows. Deterministic tests replace `ConcurrentRefreshSucceedsExactlyOnce` (spec FR-001–FR-005, FR-008; contracts/token-refresh.md).

**Independent test**: quickstart.md "Claim switch PR (03)".

- [ ] T008 Add the test helper in new `Identity.Tests/Flow/RefreshPausePoint.cs`. It registers OpenIddict handlers through `IdentityApp.StartAsync(testServices:)` for the three points in research.md R6:
  - **checked, not claimed**: `ProcessAuthenticationContext`, ordered last;
  - **claimed, not redeemed**: `ProcessSignInContext` at `RedeemTokenEntry.Descriptor.Order - 1`;
  - **redeemed, not answered**: `ProcessSignInContext` at `RedeemTokenEntry.Descriptor.Order + 1`.

  Each point:
  - holds only requests that carry a chosen header, using `TaskCompletionSource` gates with no delays;
  - reports when a request has arrived, and releases it on demand.

  It also has:
  - a "reload" option at the second point, which calls `ReloadAsync` on the tracked token entry before redemption;
  - helpers that read the token's and the authorization's status from the database;
  - a helper that tells whether a token has a `refresh_claims` row.
- [ ] T009 [P] [US1] Tests first in `Identity.Tests/Flow/RefreshTests.cs`:
  - several refreshes in a row each rotate, and the sign-in stays valid;
  - a refresh with the reload option succeeds, and nothing is revoked (spec US1 scenario 2, SC-002).

  The second test fails today with 400 (research.md R7).
- [ ] T010 [P] [US2] Tests first in `Identity.Tests/Flow/RefreshTests.cs`:
  - **Duplicate held after the check.** Request B is held at "checked, not claimed". It must see the token `valid` and no claim row for it, which proves the point's placement. Request A completes with new tokens. When B is released it gets 400 `invalid_grant`, the authorization stays valid, and A's new refresh token works.
  - **Duplicate between claim and redemption.** Winner A is held at "claimed, not redeemed" and must see a claim row for the token and the token still `valid`. Duplicate C gets 400 `invalid_grant`. When A is released it gets new tokens that work, and nothing is revoked (spec SC-001). This test fails today with both requests getting 400 (research.md R7).
- [ ] T011 [P] [US3] Test first in `Identity.Tests/Flow/RefreshTests.cs`, a duplicate after redemption. Winner A is held at "redeemed, not answered" and must see the token `redeemed` in the database. Duplicate C gets 400 `invalid_grant` and the authorization is revoked. Once A is released it gets 200 or 400; if 200, its refresh token is refused (contracts/token-refresh.md, third row). Keep `ReuseRevokesTheWholeChain` as it is (spec SC-003)
- [ ] T012 Run the Identity suite and check that exactly the two tests named in research.md R7 fail: the reload test with 400 and a revoked sign-in, and the claim-to-redemption test at its state check, because the token row is already `redeemed`. Commit T008–T011 as the tests commit
- [ ] T013 [US1] [US2] Make the switch in `Identity.Api/Connect/ConnectEndpoints.cs`:
  - refresh grants claim through `RefreshClaims.TryClaimAsync(stored.GetTokenId())`;
  - a lost claim keeps today's `invalid_grant` "The token is no longer valid.";
  - a token id that is missing or not a GUID is rejected with the same `invalid_grant` before the store is called, as today (spec.md edge cases, no test of its own);
  - remove `ClaimRefreshTokenAsync` and its `ExecuteUpdateAsync` on `OpenIddictEntityFrameworkCoreToken`.

  See T009–T011 and the whole suite pass
- [ ] T014 Remove `ConcurrentRefreshSucceedsExactlyOnce` from `Identity.Tests/Flow/RefreshTests.cs`. Delete the untracked `Identity.Tests/Flow/RefreshProbeTests.cs`. Searching `Identity.Api` for `OpenIddictEntityFrameworkCoreToken` writes must find none (quickstart.md PR 03 step 3)
- [ ] T015 Regenerate Wolverine code with `./scripts/codegen.ps1 -Service identity` and commit `Identity.Api/Internal/Generated/` on its own, only if it changed
- [ ] T016 Run the Identity suite 10 times in a row, rebuilding before the first run, and keep the results (spec SC-004). Run every check from the global rules, then `./scripts/e2e.ps1`. Rebuild the dev stack with `./scripts/dev.ps1 up -Profile infra,apps` and check sign-in and a session refresh (quickstart.md PR 03 steps 4–6). Then push and open the pull request

---

## Phase 4 — PR 04 `04-findings` (docs)

- [ ] T017 Add a "Findings" section to `specs/036-refresh-claim/research.md`: the 10 suite runs with their durations, the e2e result, the dev check, and anything that differed from R1–R8. Mark T001–T017 done

---

## Dependencies

- Phases run in order: 1 → 2 → 3 → 4, each merged before the next branch starts.
- Phase 2: T003 before T004–T005; T006 after T004; T007 last.
- Phase 3: T008 before T009–T011. T012 before T013. T014 after T013. T015–T016 last.
- User stories:
  - US4 (Phase 2) is foundational for US1–US3.
  - US1, US2 and US3 share one switch (T013) and land together in Phase 3.

## Parallel opportunities

- Phase 3: T009, T010 and T011 are separate tests in one file. Each can be written on its own once T008 exists.
- Phase 2: T004 and the test file T003 touch different files. T003 still comes first.

## Independent test criteria

| Story | Check |
|---|---|
| US1 | A refresh with the token entry reloaded before redemption succeeds, and tokens rotate over several refreshes (T009) |
| US2 | A duplicate at "checked, not claimed" or "claimed, not redeemed" gets `invalid_grant`, nothing is revoked, and the winner's tokens work (T010) |
| US3 | A duplicate at "redeemed, not answered" and sequential reuse both revoke the sign-in (T011, `ReuseRevokesTheWholeChain`) |
| US4 | Claims older than the lifetime are gone after the next claim, and newer ones stay (T003) |

## Implementation strategy

- **MVP:** Phases 2 and 3. Phase 2 alone changes no behaviour. Phase 3 delivers US1–US3 at once, because they all depend on the one switch.
- Every pull request leaves the system working:
  - PR 02 only adds an unused table and store.
  - PR 03 replaces the claim and its tests in one pull request, so the flaky test never sits on master beside the fix.
