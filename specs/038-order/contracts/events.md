# Message contract

## `Inventory.Contracts` 0.2.0 (additive), tag `inventory-contracts/v0.2.0`

```text
ReserveStock                 identity inventory.reserve-stock.v1               command → queue inventory
  TenantId   string
  OrderId    Guid
  Lines      [ ReservationLine { ProductId Guid, Quantity long } ]

ReleaseReservation           identity inventory.release-reservation.v1         command → queue inventory
  TenantId   string
  OrderId    Guid

StockReserved                identity inventory.stock-reserved.v1              event, inventory.events
  TenantId   string
  OrderId    Guid

StockReservationRejected     identity inventory.stock-reservation-rejected.v1  event, inventory.events
  TenantId   string
  OrderId    Guid
  Shortages  [ ReservationShortage { ProductId Guid, Requested long, Available long } ]   empty when a release came first

ProductAvailabilityChanged   identity inventory.product-availability-changed.v1  event, inventory.events
  TenantId   string
  ProductId  Guid
  Sku        string
  OnHand     long
  Reserved   long
  Available  long
  Version    long   product_stock.Version, +1 on every receive, adjust, reserve and release
```

- `StockChanged` (0.1.0) is unchanged and still published for receipts and adjustments.
- `ProductAvailabilityChanged` is published after commit, together with `StockChanged` for receipts and adjustments, and alone for reserve and release.
- A rejected reservation changes nothing, so it publishes no availability.

## Subscriptions and routes (topology file)

| Queue | Exchange | Keys |
|---|---|---|
| `order` | `identity.events` | `identity.tenant-created.v1`, `identity.user-registered.v1`, `identity.user-disabled.v1` |
| `order` | `product.events` | `product.product-created.v1`, `product.product-updated.v1`, `product.product-archived.v1`, `product.product-restored.v1` |
| `order` | `inventory.events` | `inventory.product-availability-changed.v1`, `inventory.stock-reserved.v1`, `inventory.stock-reservation-rejected.v1` |
| `product` | `inventory.events` | `inventory.product-availability-changed.v1` (replaces `inventory.stock-changed.v1`) |
| `inventory` | default exchange (direct) | the commands `inventory.reserve-stock.v1` and `inventory.release-reservation.v1` |

The file also gains `order.dead-letters` (a fanout exchange and a queue), as for every listening service.

## Consumer rules

- **Product events in Order**: applied only if their `Version` is newer than the copy's.
- **Availability events in Product and Order**: applied only if their `Version` is newer than `StockVersion`.
- **Reservation replies in Order**: applied only while the order is `waiting-for-stock`; otherwise they are acknowledged and ignored.
- **Commands in Inventory**: idempotent per (`TenantId`, `OrderId`), as described in research R4.
- **Tenant check**: every handler checks that the message's `TenantId` matches the `tenant-id` header, as the existing handlers do.
