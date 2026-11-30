# Data Model: Product Catalog API

## `DefaultCurrency` (table `default_currencies`, global, not tenant-owned)

| Field | Type | Rules |
|---|---|---|
| `Code` | char(3) | key; `^[A-Z]{3}$` |
| `Name` | varchar(100) | required |
| `MinorUnits` | smallint | 0–4 (check) |

**Rows**: the migration inserts EUR (Euro, 2) and USD (United States dollar, 2). There is no API to change them; new defaults come with later migrations.

## `TenantCurrency` (table `tenant_currencies`, `ITenantOwned`)

| Field | Type | Rules |
|---|---|---|
| `TenantId` | text(64) | stamped |
| `Code` | char(3) | `^[A-Z]{3}$` |
| `Name` | varchar(100) | required, 1–100 after trimming |
| `MinorUnits` | smallint | 0–4 (check); never changes |
| `CreatedAt` | timestamptz | |

- **Key**: (`TenantId`, `Code`), named `pk_tenant_currencies`.
- **Created by**: the `TenantCreated` handler (copies of the defaults), the migration (for tenants already known), and `POST /currencies`.

## `TenantSettings` (table `tenant_settings`, `ITenantOwned`)

| Field | Type | Rules |
|---|---|---|
| `TenantId` | text(64) | key |
| `DefaultCurrency` | char(3) | foreign key (`TenantId`, `DefaultCurrency`) → `tenant_currencies`, restricted on delete |

**Starting value**: `EUR` for every tenant.

## `CatalogProduct` (table `products`, `ITenantOwned`)

| Field | Type | Rules |
|---|---|---|
| `Id` | uuid | key |
| `TenantId` | text(64) | stamped |
| `Sku` | varchar(64) | required; `^[A-Za-z0-9._-]{1,64}$`; never changes |
| `NormalizedSku` | varchar(64), collation C | upper-cased SKU; unique per tenant (`ux_products_tenant_sku`) |
| `Name` | varchar(200) | required, 1–200 after trimming |
| `NormalizedName` | varchar(200), collation C | upper-cased name |
| `Description` | varchar(2000) | optional; trimmed; empty becomes null |
| `Currency` | char(3) | foreign key (`TenantId`, `Currency`) → `tenant_currencies`, restricted on delete |
| `Price` | numeric(19,4) | 0 to 999,999,999,999,999.9999 (check ≥ 0); no more decimal places than the currency's `MinorUnits` |
| `StatusId` | uuid | value of lookup `product-status` (foreign key) |
| `CreatedAt`, `UpdatedAt` | timestamptz | |

- **Indexes**: `ix_products_tenant_status_sku` (TenantId, StatusId, NormalizedSku) and `ix_products_tenant_name` (TenantId, NormalizedName).
- **Domain methods**: `CatalogProduct.Create(sku, name, description, currency, price, now)`, `Edit(name, description, currency, price, now)` (returns whether anything changed), `Archive(now)` and `Restore(now)` (each returns whether the status changed).

## Lookup `product-status`

| Code | Name |
|---|---|
| `active` | Active |
| `archived` | Archived |

Both values have fixed ids and are seeded on every start.

## Permissions and roles

| Permission | Display name | Administrator | Viewer |
|---|---|---|---|
| `product.roles.view` | View roles | ✓ | ✓ |
| `product.roles.assign` | Assign roles | ✓ | |
| `product.products.view` | View products | ✓ | ✓ |
| `product.products.manage` | Manage products | ✓ | |
| `product.settings.manage` | Manage settings | ✓ | |

## Events (`Product.Contracts` 0.1.0)

**Fields** (all four records): `ProductId` (uuid), `TenantId`, `Sku`, `Name`, `Description` (nullable), `Price` (decimal), `Currency` (code) and `Status` (`active` or `archived`).

| Record | Identity |
|---|---|
| `ProductCreated` | `product.product-created.v1` |
| `ProductUpdated` | `product.product-updated.v1` |
| `ProductArchived` | `product.product-archived.v1` |
| `ProductRestored` | `product.product-restored.v1` |

## Topology

`product.events` (topic, durable) is added to `deploy/infra/rabbitmq/topology.json`.
