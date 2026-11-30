# Contract: Product events (`Product.Contracts` 0.1.0)

**Exchange**: `product.events` (topic). The routing key is the identity.

| Event | Identity | Published when |
|---|---|---|
| `ProductCreated` | `product.product-created.v1` | a product is created |
| `ProductUpdated` | `product.product-updated.v1` | an edit changed the name, description or price |
| `ProductArchived` | `product.product-archived.v1` | an active product is archived |
| `ProductRestored` | `product.product-restored.v1` | an archived product is restored |

**Body** (each event): `ProductId`, `TenantId`, `Sku`, `Name`, `Description`, `Price`, `Currency` and `Status`, giving the product's full state after the change.

**Rules**:
- **Timing**: an event is sent only after the change commits, through the outbox.
- **Refused or no-op requests**: they send nothing.
- **Envelope**: it carries the tenant and the initiating user.
- **Changes**: the contracts change only additively. A breaking change becomes a new `.v2` record (constitution II).
