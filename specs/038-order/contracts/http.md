# HTTP contract: Order

All routes are under `/api/order/` at the gateway, which strips the prefix. Errors are problem details with a `code`.
- **Staff routes**: need a staff user with an Order role.
- **Customer routes** (`/cart`, `POST /orders`, `/my/orders`): need a customer of the tenant.
- **Everyone else**: the other kind of user, and the platform admin, get 403.

## Roles (as Inventory)

| Route | Permission | Answer |
|---|---|---|
| `GET /roles` | `order.roles.view` | catalogue with display names, `canAssign` |
| `PUT /users/{id:guid}/roles/{role}` | `order.roles.assign` | 204, idempotent |
| `DELETE /users/{id:guid}/roles/{role}` | `order.roles.assign` | 204, idempotent |

The refusals are the same as Inventory's. Customer-only permissions are not listed in the catalogue.

## Lookups

`GET /lookups/{typeCode}/values` is a signed-in route, as in Product and Inventory.

## Cart (customer)

| Route | Permission | Body | Answer |
|---|---|---|---|
| `GET /cart` | `order.cart.manage` | | `{ currency?, lines: [{ productId, sku, name, unitPrice, quantity, lineTotal, available }], units, total, actions: { canPlaceOrder } }`; an empty cart has `lines: []`, `units: 0`, `total: 0` |
| `POST /cart/lines` | `order.cart.manage` | `{ productId, quantity }` | 200 with the cart; adds to an existing line |
| `PUT /cart/lines/{productId:guid}` | `order.cart.manage` | `{ quantity }` | 200 with the cart; sets the line, adding it if missing |
| `DELETE /cart/lines/{productId:guid}` | `order.cart.manage` | | 200 with the cart; a missing line is a no-op |

Errors:

| Code | Status | When |
|---|---|---|
| `not-found` | 404 | the product is unknown to Order, or archived |
| `cart-currency` | 422 | the product's currency differs from the cart's; `detail` names the cart's currency |
| `not-enough-stock` | 422 | the line's resulting quantity exceeds what is available; the problem carries `available` |
| `validation-failed` | 400 | quantity below 1, above 999 or fractional; a resulting line above 999 |

## Orders (customer)

| Route | Permission | Body / query | Answer |
|---|---|---|---|
| `POST /orders` | `order.orders.place` | `Idempotency-Key` header, no body | 201 with the order; a repeat with the same key is 200 with the same order |
| `GET /my/orders` | `order.my-orders.view` | `size`, `after`, `includeTotal` | `{ items: [{ id, number, placedAt, status, units, total, currency }], nextCursor, total? }`, newest first |
| `GET /my/orders/{id:guid}` | `order.my-orders.view` | | the order; another customer's order is 404 |

The order body:

```json
{
  "id": "…",
  "number": 1001,
  "placedAt": "…",
  "status": "confirmed",
  "currency": "EUR",
  "total": 37.50,
  "lines": [
    { "lineNumber": 1, "productId": "…", "sku": "MUG-BLUE", "name": "Blue mug",
      "unitPrice": 12.50, "quantity": 3, "lineTotal": 37.50, "shortBy": null }
  ],
  "actions": { "canCancel": false }
}
```

- **`status`** is a lookup code.
- **`customerEmail`** appears only on the staff routes.
- **`canCancel`** is true only on the staff routes, for a Manager and a `confirmed` order.

Placing errors:

| Code | Status | When |
|---|---|---|
| `cart-empty` | 422 | the cart has no lines |
| `cart-not-orderable` | 422 | a line is unavailable or no longer covered; the cart shows which |
| `idempotency-key-missing` | 400 | no or malformed key |
| `idempotency-key-reused` | 422 | the key was already used by another customer of the shop |

## Orders (staff)

| Route | Permission | Query | Answer |
|---|---|---|---|
| `GET /orders` | `order.orders.view` | `q`, `status` (a lookup code or `all`), `size`, `after`, `includeTotal` | `{ items: [{ id, number, placedAt, customerEmail, status, units, total, currency, actions: { canCancel } }], nextCursor, total? }`, newest first |
| `GET /orders/{id:guid}` | `order.orders.view` | | the order, with `customerEmail` |
| `POST /orders/{id:guid}/cancel` | `order.orders.cancel` | | 200 with the order |

- **`q`**: digits (a leading `#` is ignored) find the order with exactly that number; any other text is a prefix of the customer's email. A bad cursor is 422 `invalid-cursor`; a bad size, status or `q` is 400.
- **Cancel errors**: 422 `order-not-cancellable` for any status but `confirmed`; 404 `not-found`.

## Inventory (changed)

- **`GET /stock` items** gain `reserved` and `available` for the row's product, across the shop's warehouses.
- **`POST /stock/adjustments`** can now be refused with 422 `stock-reserved` when on hand would fall below what is reserved; the problem carries `reserved`.

## Product (changed)

The customer catalog (029, 030) returns products with `Available > 0` instead of `OnHand > 0`. The routes are unchanged.
