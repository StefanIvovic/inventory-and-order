# Data model: Order

Every table is tenant-owned (`TenantId`, global query filter, stamped by the interceptor). Times are `timestamptz`; money is `numeric(19,4)`, as Product's price; quantities are whole numbers.

## Order database (new, `ORDER_DB_PORT=5404`)

### `local_users`, `role_assignments`

As in Inventory: `local_users` (`TenantId`, `UserId`, `UserType`, `Email`, `NormalizedEmail`, `IsDisabled`) holds staff and customers. `role_assignments` (`TenantId`, `UserId`, `Role`) holds staff roles only.

### `lookup_types`, `lookup_values`

From `BuildingBlocks.Lookups`, with one type `order-status` and the values `waiting-for-stock`, `confirmed`, `rejected` and `cancelled`, at fixed ids.

### `product_copies`

| Column | Type | Rule |
|---|---|---|
| `TenantId`, `ProductId` | key | |
| `Sku`, `Name` | text, null until a product event arrives | |
| `Price` | money, null until a product event arrives | |
| `Currency` | char(3), three capital letters (check), null until a product event arrives | |
| `IsActive` | bool | false until a product event says active |
| `Version` | long | product events applied only if newer |
| `Available` | long, default 0 | |
| `StockVersion` | long, default 0 | availability events applied only if newer |

### `carts`

| Column | Type | Rule |
|---|---|---|
| `TenantId`, `CustomerId` | key | one cart per customer per shop |
| `Currency` | char(3), null | null when the cart has no lines |
| `UpdatedAt` | timestamptz | |

### `cart_lines`

| Column | Type | Rule |
|---|---|---|
| `TenantId`, `CustomerId`, `ProductId` | key | foreign key to `carts` |
| `Quantity` | int | 1 to 999 (check) |
| `AddedAt` | timestamptz | lines are listed by it |

### `order_numbers`

`TenantId` (key) and `Next` (long). The first order of a shop gets 1001.

### `orders`

| Column | Type | Rule |
|---|---|---|
| `TenantId`, `Id` | key | `Id` is a UUID v7 |
| `Number` | long | unique per tenant |
| `CustomerId` | uuid | indexed with `PlacedAt` |
| `CustomerEmail` | text | copied from the local user when placed |
| `NormalizedCustomerEmail` | text | upper-case copy for the prefix search |
| `StatusId` | uuid → `lookup_values` | |
| `Currency` | char(3) | |
| `Total` | numeric(19,4) | equals the sum of the line totals |
| `IdempotencyKey` | uuid | unique per tenant |
| `PlacedAt`, `ConfirmedAt`, `RejectedAt`, `CancelledAt` | timestamptz | the last three are null until reached |
| `CancelledBy` | uuid, null | |

Indexes:
- (`TenantId`, `PlacedAt` desc, `Id` desc) for the staff list;
- (`TenantId`, `CustomerId`, `PlacedAt` desc, `Id` desc) for My orders;
- (`TenantId`, `NormalizedCustomerEmail`) for the search, with the column in the byte-order collation `"C"` as for `local_users`, so a prefix `LIKE` uses the index;
- (`TenantId`, `StatusId`, `PlacedAt` desc, `Id` desc) for the status filter.

### `order_lines`

| Column | Type | Rule |
|---|---|---|
| `TenantId`, `OrderId`, `LineNumber` | key | |
| `ProductId`, `Sku`, `Name` | | copied when placed |
| `UnitPrice`, `Quantity`, `LineTotal` | money, int, money | `LineTotal = UnitPrice × Quantity` |
| `ShortBy` | long, null | set when the order is rejected for this line |

## Inventory database (changes)

- **`product_stock`**: gains `Reserved` (long, default 0), with the check `0 ≤ Reserved ≤ OnHand`. `Version` is now also incremented by reserve and release.
- **`reservations`**: (`TenantId`, `OrderId`) as key, `StatusId` → `reservation-status` (`held`, `released`), `CreatedAt`, `ReleasedAt`.
- **`reservation_lines`**: (`TenantId`, `OrderId`, `ProductId`) as key, `Quantity`.
- **Lookups**: the new type `reservation-status` at fixed ids.

## Product database (changes)

`products.OnHand` is renamed to `Available`, and the catalog's partial index becomes `Available > 0`. `StockVersion` is unchanged.

## State transitions

```text
order:        waiting-for-stock ──StockReserved──▶ confirmed ──cancel (Manager)──▶ cancelled
                     └──StockReservationRejected──▶ rejected
reservation:  (none) ──ReserveStock, all lines covered──▶ held ──ReleaseReservation──▶ released
              (none) ──ReleaseReservation──▶ released   (a later ReserveStock is rejected)
```
