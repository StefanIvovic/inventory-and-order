# Data Model: Inventory

All tenant-owned tables are `ITenantOwned`, behind the global tenant filter, with `TenantId` text(64) stamped by the interceptor (constitution V). Normalized columns are upper-cased and use collation `C` (as 023 and 027).

## Inventory database (`inventory`)

### `local_users`, `role_assignments`
Copies of Product's (024, 026): user id, tenant, user type, email, disabled flag; role assignment per user per tenant. Roles: `inventory.viewer`, `inventory.operator`, `inventory.manager`.

### Lookups
`lookup_types` and `lookup_values` from `BuildingBlocks.Lookups`, with `warehouse-status`, `stock-entry-kind` and `adjustment-reason` at fixed ids (research R6).

### `warehouses`
| Column | Type | Rules |
|---|---|---|
| `Id` | uuid | |
| `TenantId` | text(64) | |
| `Code` | varchar(32) | `^[A-Za-z0-9._-]{1,32}$`, never changes |
| `NormalizedCode` | varchar(32), `C` | unique (`TenantId`, `NormalizedCode`) |
| `Name` | varchar(200) | required |
| `NormalizedName` | varchar(200), `C` | indexed with `TenantId` |
| `Address` | varchar(500) | required, free text |
| `StatusId` | → `lookup_values` | `active` or `inactive` |
| `CreatedAt`, `UpdatedAt` | timestamp | |

**Transitions**: active → inactive, only when every `stock_levels.OnHand` for the warehouse is 0. No way back in this feature.

### `product_copies`
| Column | Type | Rules |
|---|---|---|
| `TenantId`, `ProductId` | text(64), uuid | primary key |
| `Sku`, `NormalizedSku` | varchar(64) | unique (`TenantId`, `NormalizedSku`) |
| `Name`, `NormalizedName` | varchar(200) | `NormalizedName` in collation `C`, indexed with `TenantId` (stock search by name, R8) |
| `IsActive` | bool | from the event's status |
| `Version` | bigint | an event applies only if its version is greater |

### `product_stock`
One row per product: the lock target (research R2).

| Column | Type | Rules |
|---|---|---|
| `TenantId`, `ProductId` | text(64), uuid | primary key |
| `OnHand` | bigint | `check (OnHand >= 0)`; sum of the product's `stock_levels` |
| `Version` | bigint | +1 on every change |

### `stock_levels`
| Column | Type | Rules |
|---|---|---|
| `TenantId`, `ProductId`, `WarehouseId` | | primary key; FK to `warehouses`, restricted |
| `NormalizedSku` | varchar(64), `C` | copied from `product_copies` |
| `NormalizedWarehouseCode` | varchar(32), `C` | copied from `warehouses` |
| `OnHand` | bigint | `check (OnHand >= 0)`; sum of its entries |
| `UpdatedAt` | timestamp | |

Index (`TenantId`, `NormalizedSku`, `NormalizedWarehouseCode`) for the stock list, and (`TenantId`, `WarehouseId`, `NormalizedSku`) for the warehouse filter.

### `stock_entries`
Never updated or deleted.

| Column | Type | Rules |
|---|---|---|
| `Id` | uuid | |
| `Sequence` | bigint identity | history order |
| `TenantId`, `ProductId`, `WarehouseId` | | FK to `stock_levels` |
| `KindId` | → `lookup_values` | `received` or `adjusted` |
| `Quantity` | bigint | received > 0; adjusted ≠ 0 |
| `ReasonId` | → `lookup_values`, null | required when adjusted, null when received |
| `OnHandAfter` | bigint | ≥ 0 |
| `UserId` | uuid | the caller |
| `IdempotencyKey` | uuid | unique (`TenantId`, `IdempotencyKey`) |
| `CreatedAt` | timestamp | |

Index (`TenantId`, `ProductId`, `WarehouseId`, `Sequence` desc) for the history.

**Invariant**: for every `stock_levels` row, `OnHand` = Σ `Quantity` of its entries = `OnHandAfter` of its latest entry; `product_stock.OnHand` = Σ its `stock_levels.OnHand`.

## Product database (`product`), additive

| Table | Column | Type | Purpose |
|---|---|---|---|
| `products` | `Version` | bigint, default 0 | +1 on every change that publishes an event (research R4) |
| `products` | `OnHand` | bigint, default 0 | from `StockChanged.ProductOnHand` |
| `products` | `StockVersion` | bigint, default 0 | last applied `StockChanged.Version` |

New partial index for the customer catalog: (`TenantId`, `StatusId`, `NormalizedSku`) `WHERE OnHand > 0`.
