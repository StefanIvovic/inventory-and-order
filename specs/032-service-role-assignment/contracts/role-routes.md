# HTTP contract: role routes

Every service with its own roles answers these routes with these shapes. The Access page relies on nothing else. Through the gateway they are under `/api/<service>`.

| Route | Permission | Input | Answer | State |
|---|---|---|---|---|
| `GET /roles` | `<service>.roles.view` | | `{ roles: [{ name, displayName, permissions: [{ name, displayName }] }], canAssign }` | exists |
| `GET /staff` | `<service>.roles.assign` | `q`, `role`, `size` (1–100, default 25), `after` | `{ items: [{ id, email, roles, actions: { canAssignRoles } }], nextCursor }` | new |
| `GET /users/{id}/roles` | `<service>.roles.assign` | | `{ id, email, roles, actions: { canAssignRoles } }` | new |
| `PUT /users/{id}/roles/{role}` | `<service>.roles.assign` | | 204, also when already held | exists |
| `DELETE /users/{id}/roles/{role}` | `<service>.roles.assign` | | 204, also when not held | exists |

- `GET /staff` lists the tenant's active staff only, ordered by email. People whose email the service doesn't know yet have `email: null` and come last. `q` is a prefix of the email, ignoring case. `role` is one role name. `nextCursor` is null on the last page.
- `GET /users/{id}/roles` also answers for disabled staff, with `canAssignRoles: false`.
- `roles` holds role names. Names for people to read come from `GET /roles`.

Errors:

| Code | Status | When |
|---|---|---|
| `permission-denied` | 403 | the caller lacks the permission |
| `validation-failed` | 400 | `size` outside 1–100, `q` longer than 256, or a role that isn't one of the service's tenant roles |
| `invalid-cursor` | 422 | malformed `after` |
| `not-found` | 404 | unknown user, another tenant's user, or a customer |
| `user-disabled` | 409 | giving a role to a disabled user |
| the service's own code | 409 | removing from yourself the role that lets you assign roles |

Every 409 and 422 carries a `detail` written for the person using the page. The page shows it as it is.

## Adding a service

1. Answer the routes above, and cover them with the same tests as the existing services.
2. Add one entry, label and address, to `access/access-services.ts` in the backoffice.
