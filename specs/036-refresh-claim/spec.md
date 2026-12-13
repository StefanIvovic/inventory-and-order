# Feature Specification: Refresh token claim table

**Feature Branch**: `036-refresh-claim/01-spec`

**Created**: 2026-12-13

**Status**: Draft

**Input**: Move Identity's one-winner claim on a refresh token out of the sign-in server's own token records into a separate record that Identity owns, so refreshes no longer depend on a stale in-memory copy of the token and a concurrent refresh cannot make the winner fail. Owner decisions:

- Keep strict replay protection: reusing a redeemed refresh token revokes the whole sign-in.
- Legitimate concurrency is the gateway's job, and the gateway already refreshes once per session.
- Tests are deterministic.
- Delivery is a spec PR, then a PR for the table, then a PR switching the claim with its tests.

## Background

A refresh exchanges a refresh token for new tokens. Each refresh token may be used once. If a used one comes back, the sign-in server treats it as theft and revokes the whole sign-in: the sign-in itself and every token issued under it.

Identity adds its own step to this. When several refresh requests carrying the same token pass the server's check at the same moment, only the first to claim the token continues. The others get a quiet "invalid grant" before they can trigger the theft response. Today that claim is written into the sign-in server's own token record.

A deterministic probe on 2026-12-13 showed two faults in this:

1. **Normal refreshes work by accident.** The claim marks the token record as used, but the request still holds an earlier copy of it in memory that says "unused". The server then redeems that copy and succeeds. When the probe reloaded the copy from the database first, a single ordinary refresh was treated as theft and revoked the whole sign-in.
2. **A late duplicate makes every request fail.** A duplicate that reaches the server after the winner's claim sees the token as used and revokes the sign-in. That revocation changes every token record, including the winner's. The winner then fails its own redemption. All requests get "invalid grant", so the existing test that expects exactly one success fails at random, including on master.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - An ordinary refresh succeeds on its own merits (Priority: P1)

A signed-in user's session is refreshed by the gateway. The refresh succeeds and returns new tokens. It no longer depends on a stale copy of the token held in memory.

**Why this priority**: Every signed-in user depends on refreshes every 15 minutes. Today they succeed by accident, and an upgrade or a small code change could turn every refresh into a sign-out.

**Independent Test**: Sign in, then refresh once while the token is read again from the database just before it is redeemed. The refresh succeeds, the tokens rotate, and nothing is revoked.

**Acceptance Scenarios**:

1. **Given** a signed-in user with a valid refresh token, **When** the token is refreshed once, **Then** new tokens are returned, the old refresh token stops working, and the sign-in stays valid.
2. **Given** the same user, **When** the token record is re-read from storage just before it is redeemed, **Then** the refresh still succeeds and nothing is revoked.
3. **Given** a refresh that succeeded, **When** the new refresh token is used, **Then** it succeeds too. Rotation keeps working over several refreshes.

---

### User Story 2 - A duplicate refresh during the winner's refresh does not sign the user out (Priority: P1)

Two refresh requests carry the same token at almost the same time. The first one wins and receives new tokens. The duplicate gets a quiet "invalid grant" and revokes nothing. This holds whether the duplicate passed the server's check before or after the winner's claim, as long as it arrives before the winner has redeemed the token.

**Why this priority**: This is the fault that makes the test fail at random. Without the gateway's protection, it would sign a user out.

**Independent Test**: Hold the winner at a fixed point after its claim and before its redemption, send the duplicate, then release the winner. The winner gets new tokens, the duplicate gets "invalid grant", and the sign-in stays valid.

**Acceptance Scenarios**:

1. **Given** a request that has passed the server's check and is held before its claim, **When** another request with the same token claims it and completes, **Then** the held request, once released, gets "invalid grant" and nothing is revoked.
2. **Given** a winner held after its claim and before its redemption, **When** a duplicate with the same token arrives and completes, **Then** the duplicate gets "invalid grant", nothing is revoked, and the winner, once released, gets new tokens that work.

---

### User Story 3 - Reuse after redemption is still treated as theft (Priority: P1)

A refresh token that has already been redeemed comes back. The sign-in server treats it as theft and revokes the whole sign-in, as it does today.

**Why this priority**: Strict replay protection is a deliberate security choice. The new claim must not weaken it.

**Independent Test**: Refresh once. Reuse the old token after the refresh completed. The sign-in is revoked and the new refresh token no longer works.

**Acceptance Scenarios**:

1. **Given** a token that was refreshed and redeemed, **When** the old token is sent again, **Then** the request gets "invalid grant", the sign-in is revoked, and the newer refresh token is refused.
2. **Given** a winner held after it redeemed the token and before it answered, **When** a duplicate with the same token arrives, **Then** the duplicate triggers the theft response, as reuse does today.

---

### User Story 4 - Old claims do not pile up (Priority: P3)

Claims are kept only as long as the token they protect could still be used. Older claims are removed when a later claim is recorded, without anyone having to do it.

**Why this priority**: Housekeeping. It is a bounded growth of one small row per refresh, but it should not grow forever.

**Independent Test**: Record claims older than the refresh token lifetime, record a new claim, and see only the old ones removed.

**Acceptance Scenarios**:

1. **Given** claims older than the refresh token lifetime and newer ones, **When** a new claim is recorded, **Then** only the older claims are gone.

### Edge Cases

- **The winner fails after claiming** (for example the user was disabled at that moment, or storage fails). The claim stays, so that token can never be refreshed again, and the user signs in again. This matches today's behaviour, where a failed refresh after the claim also used up the token.
- **A token with no storage record** cannot be claimed. It is refused as today. This check is kept but has no test of its own, because a real refresh token always carries a storage record.
- **Many duplicates at once.** Exactly one claims; every other gets "invalid grant". None revokes anything unless it arrives after the winner redeemed.
- **Storage is unavailable during the claim.** The request fails with a server error, not a success. No tokens are issued.
- **Authorization code exchange** is unchanged. Only refresh requests are claimed.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Identity MUST NOT change the sign-in server's own token records to claim a refresh token.
- **FR-002**: Identity MUST record a claim for a refresh token in a record it owns, keyed by the token's identity. The first request to record it wins, and recording MUST be a single atomic step.
- **FR-003**: A refresh request that fails to record the claim because another request already holds it MUST get "invalid grant" and MUST NOT revoke anything.
- **FR-004**: An ordinary refresh MUST succeed whether or not the token record is read again from storage before it is redeemed.
- **FR-005**: A refresh token that has already been redeemed MUST still revoke the whole sign-in when it is reused. The reuse setting stays as it is.
- **FR-006**: Claims older than the refresh token lifetime MUST be removed automatically, at the latest when the next claim is recorded.
- **FR-007**: The behaviour for clients (the gateway's two sign-in clients) MUST be unchanged: same responses, same token lifetimes, same rotation.
- **FR-008**: The tests for concurrent refreshes MUST be deterministic. They hold a request at a named point in the server's processing and never rely on timing.
- **FR-009**: The 012 research note on concurrent refresh MUST be corrected: a late duplicate could make the winner's own response fail, not only revoke its new token, before this feature.

### Key Entities

- **Refresh claim**: one per refresh token that a request has started to redeem. Holds the token's identity and when it was claimed. Owned by Identity and separate from the sign-in server's records. Removed once older than the refresh token lifetime.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In the deterministic test where a duplicate arrives between the winner's claim and its redemption, the winner gets new tokens and the sign-in stays valid in 100% of runs.
- **SC-002**: An ordinary refresh succeeds in 100% of runs even when the token record is re-read just before it is redeemed.
- **SC-003**: Reuse of a redeemed refresh token revokes the sign-in in 100% of runs, as before.
- **SC-004**: The Identity test suite passes in CI without the random concurrent-refresh failure: 10 consecutive full suite runs with no failure.
- **SC-005**: Right after any claim is recorded, no claim older than the refresh token lifetime (12 hours) remains in storage.

## Assumptions

- The gateway remains the only refresh client, refreshes once per session at a time (single flight), and runs as one instance. Running several gateway instances would need shared coordination. That is out of scope.
- Old claims are removed as part of recording a new one, not on a timer. A claim only needs to outlive the token it protects (12 hours), and every new claim first clears the expired ones, so storage cannot grow without bound (research R4).
- The claim record is not tenant-scoped. Refresh tokens are identified globally.
- The uncommitted probe file is evidence only. It is deleted when the deterministic tests replace it.
- No change to the gateway, the sign-in server's settings, or the sign-in pages.
