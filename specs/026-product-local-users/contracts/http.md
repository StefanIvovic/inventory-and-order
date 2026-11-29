# Contract: Product HTTP (026)

All routes are tenant routes (the default policy). Through the gateway they are prefixed with `/api/product`.

## `GET /roles` (changed)

The response shape is unchanged, and `product.roles.view` is still required. Two things change:
- `canAssign` is `true` exactly when the caller holds `product.roles.assign`.
- The administrator role now lists both permissions, sorted by display name: "Assign roles", then "View roles".

## `PUT /users/{id:guid}/roles/{role}` (new)

| Case | Answer |
|---|---|
| Caller lacks `product.roles.assign` | 403, `missingPermissions: ["product.roles.assign"]` |
| `role` is not a Product tenant role | 400 `validation-failed`, error on `Role` |
| `id` is not a staff user of the caller's tenant known to Product (unknown, another tenant, or a customer) | 404 `user` |
| The user is disabled | 409 `user-disabled` |
| Already assigned | 204, no change |
| Assigned | 204; the user's next request has the role's permissions |

## `DELETE /users/{id:guid}/roles/{role}` (new)

| Case | Answer |
|---|---|
| Caller lacks `product.roles.assign` | 403, `missingPermissions: ["product.roles.assign"]` |
| `role` is not a Product tenant role | 400 `validation-failed` |
| `id` is not a staff user of the caller's tenant known to Product | 404 `user` |
| The caller removes their own `product.administrator` | 409 `cannot-remove-own-admin` |
| Not assigned | 204, no change |
| Removed | 204; the user's next request no longer has those permissions |

The permission check runs first, then validation, then the user lookup, as in Identity.

## No-roles route test

The test must now check exactly these three routes:
- `DELETE /users/{id:guid}/roles/{role} (Tenant)`
- `GET /roles (Tenant)`
- `PUT /users/{id:guid}/roles/{role} (Tenant)`
