# Inventory and Order

A multi-tenant inventory and order platform built as .NET 10 microservices. Every tenant has its own staff and customers, and every service owns its data, its roles and its permissions. Services talk to each other only through events on RabbitMQ, and the browser talks only to the gateway.

## Architecture

```mermaid
flowchart LR
    browser(["🌐 Browser"])
    gateway["<b>Gateway</b><br/>YARP + BFF<br/>the only public address"]

    backoffice["<b>Backoffice SPA</b><br/>/backoffice · staff"]
    storefront["<b>Storefront SPA</b><br/>/shop · customers"]

    subgraph identitybox ["Identity · /connect /account /api/identity"]
        direction LR
        identity["<b>Identity API</b><br/>sign-in, tokens,<br/>tenants, users"]
        identitydb[("Postgres")]
        identity --- identitydb
    end

    subgraph productbox ["Product · /api/product"]
        direction LR
        product["<b>Product API</b><br/>catalog"]
        productdb[("Postgres")]
        product --- productdb
    end

    subgraph inventorybox ["Inventory · /api/inventory"]
        direction LR
        inventory["<b>Inventory API</b><br/>stock"]
        inventorydb[("Postgres")]
        inventory --- inventorydb
    end

    subgraph orderbox ["Order · /api/order"]
        direction LR
        order["<b>Order API</b><br/>orders, saga"]
        orderdb[("Postgres")]
        order --- orderdb
    end

    subgraph paymentbox ["Payment · /api/payment"]
        direction LR
        payment["<b>Payment API</b><br/>payments"]
        paymentdb[("Postgres")]
        payment --- paymentdb
    end

    rabbit[["<b>RabbitMQ</b><br/>integration events<br/>sent after commit"]]

    browser ==>|"cookie only,<br/>no tokens"| gateway
    gateway --> backoffice
    gateway --> storefront
    gateway --> identitybox
    gateway --> productbox
    gateway --> inventorybox
    gateway --> orderbox
    gateway --> paymentbox

    identitybox -.-> rabbit
    productbox <-.-> rabbit
    inventorybox <-.-> rabbit
    orderbox <-.-> rabbit
    paymentbox <-.-> rabbit

    classDef client fill:#eef2f7,stroke:#64748b,color:#0f172a
    classDef edge fill:#dbeafe,stroke:#2563eb,color:#0f172a,stroke-width:2px
    classDef spa fill:#f1f5f9,stroke:#94a3b8,color:#0f172a
    classDef api fill:#dcfce7,stroke:#16a34a,color:#0f172a
    classDef db fill:#fef9c3,stroke:#ca8a04,color:#0f172a
    classDef bus fill:#ffedd5,stroke:#ea580c,color:#0f172a,stroke-width:2px

    class browser client
    class gateway edge
    class backoffice,storefront spa
    class identity,product,inventory,order,payment api
    class identitydb,productdb,inventorydb,orderdb,paymentdb db
    class rabbit bus

    style identitybox fill:#f8fafc,stroke:#94a3b8
    style productbox fill:#f8fafc,stroke:#94a3b8
    style inventorybox fill:#f8fafc,stroke:#94a3b8
    style orderbox fill:#f8fafc,stroke:#94a3b8
    style paymentbox fill:#f8fafc,stroke:#94a3b8
```

- **Gateway**: the only public address. It signs users in with Identity as a confidential OpenID Connect client and keeps tokens on the server, and forwards the access token to each API. The browser holds only an encrypted, HttpOnly cookie.
- **Identity**: issues short-lived access tokens that carry the user, tenant and user type only. It manages tenants, staff users and its own roles. Its value lists (user types, staff statuses) are lookups read from `/api/identity/lookups/{type}/values`; the UIs hold no lists of their own.
- **Each service**: validates the token itself, checks permissions from its own database, and keeps a local copy of the users it needs from Identity's events.
- **Messaging**: every change and its events are saved in one transaction, and events are sent only after commit (transactional outbox).

### Data ownership

Only the owner writes its data. A service that needs another service's data keeps a read-only copy, changed only by the owner's events, and its screens read that copy instead of calling the owner. To change data it does not own, a service asks the owner.

| Data | Owner | Copied by |
|---|---|---|
| Tenants, users, their status | Identity | Product, Inventory, Order (local users) |
| Product SKU, name, active status | Product | Inventory (product copy) |
| Product price and currency | Product | Order (product copy) |
| Stock quantity, reserved and available | Inventory | Product and Order (available per product) |
| Stock movements | Inventory | none |
| Warehouses | Inventory | none |

Built so far: Identity, the gateway, the backoffice and storefront SPAs, and the Product and Inventory services. The Order and Payment services come next.

## Run it locally

### Prerequisites

- Docker Desktop (Compose 2.20 or later)
- .NET SDK 10.0.405 (pinned in `global.json`)
- PowerShell 7

### Start

```powershell
./scripts/restore-feed.ps1 -Service identity
./scripts/dev.ps1 up -Profile infra,apps
```

The first command builds the shared packages Identity depends on into the local feed (`artifacts/packages`). The second builds the images and starts RabbitMQ, the Identity database, Identity, the gateway and the backoffice app, then waits until they are healthy, together with the backoffice and storefront apps. Only the gateway publishes an application port.

### Use

| What | Where |
|---|---|
| Backoffice | http://localhost:8080/backoffice/ (the platform admin manages tenants under Tenants; tenant staff manage staff users under Users, and give and remove roles in every service under Access, which shows what each role allows; the theme menu in the top bar chooses light, dark or system mode and the color, saved in the browser) |
| Storefront of the demo shop | http://localhost:8080/shop/demo/ (the same look as the backoffice; its theme menu is saved apart from the backoffice's) |
| Backoffice sign-in (through the gateway) | http://localhost:8080/bff/backoffice/login |
| Storefront sign-in for the demo shop | http://localhost:8080/bff/shop/demo/login |
| Signed-in user | http://localhost:8080/bff/backoffice/user |
| Identity discovery document | http://localhost:8080/.well-known/openid-configuration |
| RabbitMQ management | http://127.0.0.1:15672 |
| Identity database | `127.0.0.1:5401` |

Accounts and passwords for development are in `deploy/dev.env`: the platform admin (`PLATFORM_ADMIN_*`) and the admin of the demo tenant (`DEMO_ADMIN_*`), both created on first start.

### Stop

```powershell
./scripts/dev.ps1 down    # stop, keep data
./scripts/dev.ps1 reset   # stop and delete data
```

### Work on the web apps with live reload

```powershell
./scripts/dev.ps1 up -Profile infra,apps -WebDev
./scripts/dev.ps1 reset -WebDev
```

`-WebDev` runs the Angular dev servers for the backoffice and the storefront in containers with the source mounted, and points the gateway at them. Keep using http://localhost:8080/backoffice/ and http://localhost:8080/shop/demo/; changes show up within a few seconds.

### Tests

```powershell
dotnet test src/building-blocks/BuildingBlocks.slnx
dotnet test src/services/identity/Identity.slnx
dotnet test --solution src/gateway/Gateway.slnx
./scripts/e2e.ps1
```

The `dotnet test` lines run on your machine. To run the .NET suites on Linux in the pinned SDK image, the same way CI does, use `./scripts/test.ps1` (all suites) or `./scripts/test.ps1 -Suite Identity` (one of `BuildingBlocks`, `RepoChecks`, `Identity`, `Product`, `Inventory`, `Order`, `Gateway`). It tests a copy of your working tree, uncommitted files included, prints `PASS` or `FAIL` per suite, and leaves your build output and the dev stack alone.

Tests start their own throwaway containers and never touch the dev stack. Docker must be running. `scripts/e2e.ps1` runs the browser tests against a full copy of the system in the compose project `e2e-test`, then always removes it. It includes screenshot and contrast checks of the backoffice, and layout and contrast checks of the storefront (no pictures). After an intended change to the backoffice's look, `./scripts/e2e.ps1 -UpdateSnapshots` takes new pictures in the same container; pictures are committed only when the owner asks for it. Backoffice and storefront unit tests run in the Node image (shown for the backoffice; use `src/web/storefront` for the storefront):

```powershell
$node = (Select-String -Path deploy/versions.env -Pattern '^NODE_IMAGE=(.+)$').Matches[0].Groups[1].Value
docker run --rm -v "${PWD}/src/web/backoffice:/app" -w /app $node sh -c "npm ci && npx ng test --no-watch"
```

More about the dev stack, ports and settings: [deploy/README.md](deploy/README.md).
