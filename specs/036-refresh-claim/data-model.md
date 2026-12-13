# Data Model: Refresh token claim table

## RefreshClaim (Identity)

One row per refresh token that a request has started to redeem. Owned by Identity and separate from OpenIddict's tables. Not tenant-scoped.

| Field | Type | Rules |
|---|---|---|
| `TokenId` | uuid | Primary key. The OpenIddict token entry id from the refresh token principal (`oi_tkn_id`). No foreign key to `openiddict_tokens`, so OpenIddict can prune or revoke its rows freely |
| `ClaimedAt` | timestamptz | Required. Set from `TimeProvider` when the claim is recorded |

- **Table:** `refresh_claims`
- **Index:** `ix_refresh_claims_claimed_at` on `"ClaimedAt"`, for removal.
- **Lifecycle:** inserted once by the winning request, never updated. Deleted when a later claim runs and `ClaimedAt` is older than the refresh token lifetime (12 hours).
- **Migration:** `RefreshClaims`. It creates the table and index only and touches no existing table.

## RefreshClaims (store, Identity.Api/Connect)

| Member | Behaviour |
|---|---|
| `Task<bool> TryClaimAsync(Guid tokenId, CancellationToken)` | Deletes claims older than the lifetime, then inserts this token's claim with `ON CONFLICT DO NOTHING`. Returns `true` when this call inserted the row. Runs outside any transaction, so the claim commits at once |
| `Lifetime` | The refresh token lifetime, 12 hours, shared with the OpenIddict server setup so the two cannot drift |

## Unchanged

- OpenIddict's `openiddict_tokens` and `openiddict_authorizations`: Identity code no longer writes them. OpenIddict's own status, redemption and revocation behave as configured (`SetRefreshTokenReuseLeeway(null)`).
