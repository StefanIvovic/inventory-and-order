# Contract: shop name in the session, and the backoffice's theme

## Identity: `tenant_name` claim

| Claim | Who gets it | Identity token | Access token |
|---|---|---|---|
| `tenant_name` | users with a tenant (staff and customers) | yes | no |

- Value: the tenant's name, as stored.
- The platform admin has no tenant and gets no `tenant_name`.
- Issued wherever the existing claims are (authorization code and refresh token exchanges).

## Gateway: `GET /bff/backoffice/user`

Unchanged route, status codes and existing fields; one field added.

```json
{
  "userId": "8a1e…",
  "userType": "staff",
  "tenantId": "3f0c…",
  "tenantName": "Demo Shop",
  "email": "admin@demo.local",
  "logoutUrl": "/bff/backoffice/logout?sid=…"
}
```

- `tenantName`: the session's `tenant_name` claim, or `null` when the session has none (the platform admin, or a session from before this change).
- The storefront's `GET /bff/shop/{slug}/user` gets the same field from the same code.

## Backoffice: top bar text

| Session | Top bar |
|---|---|
| staff with `tenantName` | `Backoffice – {tenantName}` |
| platform admin | `Backoffice – Platform` |
| staff without `tenantName` | `Backoffice` |

## Backoffice: theme storage

`localStorage["backoffice.theme"]` = `{"mode":"light"|"dark"|"system","palette":"azure"|"blue"|"cyan"|"green"|"violet"|"magenta"|"rose"|"orange"}`. Any other content, or no content, means `system` and `azure`.
