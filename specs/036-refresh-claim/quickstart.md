# Quickstart: validating the refresh claim table

All runs use the pinned SDK image and Testcontainers. Nothing touches the dev stack.

## Claims table PR (02)

1. `./scripts/test.ps1 -Suite Identity` passes, including the `RefreshClaims` store tests:
   - one winner when many claims race for the same token;
   - a different token claims independently;
   - claims older than 12 hours are removed by the next claim, and newer ones are kept.
2. The migration `RefreshClaims` creates only `refresh_claims` and its index. The migration's `Up` and `Down` change no other table.
3. Nothing in `ConnectEndpoints` uses the store yet. Behaviour is unchanged.

## Claim switch PR (03)

1. Before the switch, the new flow tests fail for the reasons in research R7:
   - reload before redemption gets 400;
   - a duplicate between claim and redemption makes both requests get 400.
2. After the switch, `./scripts/test.ps1 -Suite Identity` passes. `ConcurrentRefreshSucceedsExactlyOnce` and the probe file are gone.
3. `grep` finds no write to `openiddict_tokens` or `OpenIddictEntityFrameworkCoreToken` in `Identity.Api` outside OpenIddict's own setup.
4. SC-004: the Identity suite passes 10 times in a row in the pinned SDK image.
5. `./scripts/e2e.ps1` passes. The gateway's sign-in and refresh through the real Identity are unchanged.
6. After rebuilding with `./scripts/dev.ps1 up -Profile infra,apps`, signing in on the dev stack still works, and the session survives a refresh.
