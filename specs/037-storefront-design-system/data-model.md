# Data model: Storefront design system

No server data changes. The storefront keeps one value in the browser and reads one field it already receives.

## Theme choice (browser `localStorage`)

| Key | Value | Rules |
|---|---|---|
| `storefront.theme` | JSON `{ "mode": "light" \| "dark" \| "system", "palette": "<code>" }` | Written when the customer picks a mode or color. Unknown, missing or unreadable values fall back to `system` and `azure`. Separate from the backoffice's `backoffice.theme` |

Palette codes: `azure` (default), `blue`, `cyan`, `green`, `violet`, `magenta`, `rose`, `orange`, the same as the backoffice.

## Signed-in user (gateway `GET /bff/shop/{slug}/user`, unchanged)

The storefront's `SessionUser` type gains the `tenantName` field the gateway has returned since 033 (`string | null`). The top bar and footer show it, falling back to the slug when it is `null` or the visitor has not signed in.
