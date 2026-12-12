# Data model: Backoffice design system on Material 3

No database changes in any service.

## Theme choice (browser only)

Kept in the browser's `localStorage` under `backoffice.theme` (research R6).

| Field | Values | Default | Rule |
|---|---|---|---|
| `mode` | `light`, `dark`, `system` | `system` | An unknown value counts as the default |
| `palette` | `azure`, `blue`, `cyan`, `green`, `violet`, `magenta`, `rose`, `orange` | `azure` | An unknown value counts as the default |

- Applied to `<html>`: `color-scheme` (`light`, `dark`, or `light dark` for System) and `data-palette`.
- Not tied to the person or the shop. Blocked storage means defaults, with no error.

## Shop name (sign-in)

- **Claim** `tenant_name` in Identity's identity token, for users with a tenant; the value is the tenant's name. Never in the access token.
- **Field** `tenantName` in the gateway's signed-in user response: the claim's value, or `null`.

See [contracts/session-and-theme.md](contracts/session-and-theme.md).

## Navigation entry (backoffice code)

One definition per menu entry, used by the menu, the breadcrumbs and the Home cards.

| Field | Example |
|---|---|
| `label` | `Access` |
| `path` | `/access` |
| `icon` | `admin_panel_settings` |
| `description` | `Give and remove roles in every service.` |
| visibility | the existing rule for that entry (user type and lookups), unchanged |
