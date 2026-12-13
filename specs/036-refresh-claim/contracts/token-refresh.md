# Contract: refresh at `/connect/token`

The request and response shapes do not change. This contract fixes what happens when the same refresh token arrives more than once, by where the first request (the winner) is in its processing when the second one arrives.

| Second request arrives | Second request gets | Winner gets | Sign-in (authorization and its tokens) |
|---|---|---|---|
| After the check, before the winner's claim, and it loses the claim | 400 `invalid_grant` | new tokens | stays valid |
| After the winner's claim, before its redemption | 400 `invalid_grant` | new tokens | stays valid |
| After the winner's redemption | 400 `invalid_grant` (reuse) | not fixed by this contract; any refresh token it receives is refused | revoked |
| After the winner finished (sequential reuse) | 400 `invalid_grant` (reuse) | — | revoked; the newer refresh token is refused |

A single refresh returns new access, refresh and identity tokens. The old refresh token stops working, and the sign-in stays valid. This holds even if OpenIddict reads the token entry again before redeeming it.

Errors keep today's codes:
- `invalid_grant` "The token is no longer valid." for a lost claim;
- OpenIddict's `invalid_grant` ID2012 for reuse.

A storage failure while claiming is a 500 and issues no tokens.
