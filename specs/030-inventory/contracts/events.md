# Event contract

## `Inventory.Contracts` 0.1.0 (new), exchange `inventory.events` (topic)

```text
StockChanged  identity inventory.stock-changed.v1
  TenantId         string
  ProductId        Guid
  Sku              string
  WarehouseId      Guid
  WarehouseCode    string
  EntryId          Guid
  WarehouseOnHand  long
  ProductOnHand    long
  Version          long   per product, +1 on every change
```

Published after commit for every receipt and adjustment (not for idempotent repeats).

## `Product.Contracts` 0.2.0 (additive)

`ProductCreated`, `ProductUpdated`, `ProductArchived`, `ProductRestored` gain `Version` (long), the product's version after the change. Identities stay `product.product-*.v1`, because the change is additive (constitution II).

## Subscriptions (topology file)

| Queue | Exchange | Keys |
|---|---|---|
| `inventory` | `identity.events` | `identity.tenant-created.v1`, `identity.user-registered.v1`, `identity.user-disabled.v1` |
| `inventory` | `product.events` | `product.product-created.v1`, `product.product-updated.v1`, `product.product-archived.v1`, `product.product-restored.v1` |
| `product` | `inventory.events` | `inventory.stock-changed.v1` |

Plus `inventory.dead-letters` (fanout exchange and queue), as every listening service.

## Consumer rules

- Apply an event only if its `Version` is greater than the stored one; otherwise acknowledge and ignore it.
- A Product event before Inventory knows the tenant is applied anyway (the copy is keyed by tenant and product).
