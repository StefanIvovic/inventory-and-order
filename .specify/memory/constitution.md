# Inventory & Order Fulfillment Constitution

## Core Principles

### I. Microservices, Independently Deployable (NON-NEGOTIABLE)

The system is a microservices architecture. Every service MUST build, test, package and deploy
from its own folder (`src/services/<name>/`) without any other service being built, running or
redeployed.

- A service MUST own its data in its own PostgreSQL container. No service reads or writes
  another service's database.
- Only the owning service writes its data. Another service MAY keep a read-only copy of data it
  needs. The copy changes only from the owner's integration events, applied in version order, and
  no route or screen of the copying service edits it.
- Each part of a screen MUST get its data from the service that part belongs to, served from that
  service's own data or copy, and MUST NOT call another service's API for it, so only that service's
  roles apply.
- To change data it does not own, a service or screen asks the owner, through the owner's API or a
  command message, and the owner decides.
- The README's data ownership table lists each kind of data, its owner and the services that keep a
  copy. A feature that adds or removes a copy updates the table.
- A service's Docker build context MUST be only its own folder. Shared packages come in through a
  BuildKit named context for the local package feed.
- No project reference may point outside the service's own folder.
- Synchronous call chains between services are forbidden. Collaboration happens through
  asynchronous integration events. REST is for client queries through the gateway. A rare
  service-to-service HTTP call MUST use the client-credentials flow and MUST NOT be part of a chain.
- Each service has its own CI workflow, triggered only by changes to its own folder.

Rationale: if services must change or deploy together, the result is a distributed monolith,
which defeats the purpose of the project.

### II. Shared Code Only via Versioned Packages

The only shared code is:

- **BuildingBlocks**: infrastructure only (tenancy, authentication, permission plumbing, telemetry,
  Wolverine setup, problem details, base handlers). It MUST NOT contain domain types or business
  rules.
- **`<Service>.Contracts`**: one library per publishing service, containing only integration message
  records with an explicit Wolverine message identity (e.g. `order.order-placed.v1`). The
  publishing service owns it. Consumers reference only the contracts packages they need.

Both are consumed only as NuGet packages: a local folder feed at `artifacts/packages/`, MinVer
versions from per-package tag prefixes, and versions pinned per service in that service's
`Directory.Packages.props`. Contract changes MUST be additive only. A breaking change MUST be
introduced as a new versioned message (`...v2`) and published alongside the old one until all
consumers have migrated.

Rationale: pinned versions let each service upgrade its dependencies on its own schedule.

### III. Handlers Hold All Logic; the Domain Holds All Rules

- All application logic MUST live in Wolverine handlers. HTTP routes only map to handlers (e.g.
  `MapPostToWolverine<TCommand, TResult>`), and endpoint classes contain no logic.
- Business rules and invariants MUST live in the domain model (aggregates and domain services),
  which has no dependency on HTTP, persistence or permissions. Domain violations raise
  `DomainException`, which is mapped centrally to 409/422 problem details.
- HTTP-triggered commands use the `CommandHandler<TDbContext>` base class (user, permissions,
  database). Message-triggered work uses `MessageHandler<TDbContext>` with `IEventContext` (tenant, correlation and
  initiating user from message headers, with no permission access). Logic shared by both lives in
  the domain.
- Code is organized in vertical slices: `Features/<Area>/<UseCase>/`, one folder per use case
  named after its command or query (e.g. `Features/Products/CreateProduct/`). It holds the command
  or query with its validator, the handler and the endpoint, one file each. Types shared by
  several use cases of one area (field rules, views, cursors) live in `Features/<Area>/`. Event
  handlers are use cases too, in a folder named `On<Event>` (e.g.
  `Features/LocalUsers/OnTenantCreated/`), so the folder's namespace does not hide the event type.
- Exception: Identity's OpenID Connect protocol endpoints and its server-rendered sign-in and
  sign-out pages use the framework's sign-in, sign-out and challenge APIs directly, because a
  message handler cannot. They contain authentication only and no business rules.

### IV. Transactional Consistency and Reliable Messaging (NON-NEGOTIABLE)

- Every handler runs in one database transaction through Wolverine's automatic transactions and
  EF Core integration. Entity changes and outgoing messages (durable outbox) commit together, and
  messages are dispatched only after the commit. Any exception rolls back everything, so nothing
  is saved and nothing is sent.
- Handlers MUST NOT call `SaveChangesAsync` themselves.
- Handlers MUST NOT perform side effects outside their own database (email, SMS, external APIs,
  files). Such effects MUST be triggered by publishing an event for the owning service.
- Every message handler MUST be idempotent. The durable inbox deduplicates messages, and handlers
  MUST tolerate redelivery anyway.
- Cross-service consistency is handled by the orchestrated `OrderFulfillmentSaga` and its
  compensating actions, never by distributed transactions.
- HTTP idempotency keys are stored in PostgreSQL in the same transaction as the operation.

### V. Multi-Tenancy by Default (NON-NEGOTIABLE)

- Every tenant-owned entity in every service carries `TenantId`. An EF Core global query filter
  restricts every query to the current tenant, and a SaveChanges interceptor stamps `TenantId`.
  Code never sets it by hand.
- The tenant is resolved from the JWT `tenant_id` claim for HTTP requests, and from the `tenant-id`
  message header for messages.
- Access to another tenant's resource MUST behave as not found (404).
- A user belongs to exactly one tenant. The platform admin has no tenant.

### VI. Decentralized Authorization with Explicit Checks

- The Identity Service (OpenIddict + ASP.NET Identity) does authentication only. Access tokens
  carry `sub`, `tenant_id` and `user_type` (staff, customer, platform) and MUST NOT carry roles or
  permissions.
- Each service owns its authorization: fixed permissions and fixed roles defined in its own code,
  and user-to-role assignments per tenant in its own database. All customers receive a fixed
  default permission set defined in code, with no per-customer assignments. Ownership rules (e.g.
  a customer sees only their own orders) are enforced in handlers.
- Permission checks MUST be explicit calls to the injected `IPermissionManager` (`EnsureAsync`,
  `EnsureAllAsync`, `HasAsync`, `HasAnyAsync`, `HasAllAsync`, `GetGrantedAsync`), never
  authorization attributes or policies. A failed `Ensure*` produces 403 problem details that list
  the missing permissions. Route-category markers and policies (tenant default, platform-only,
  allow-list) are allowed, because they check who the caller is, not what the caller may do.
- An option the user explicitly requested but lacks permission for MUST fail with 403, never be
  skipped silently. An automatic side effect the user lacks permission for is skipped.
- Permission caches MUST be invalidated only by returning `PermissionAssignmentsChanged` from
  the handler that changed the role assignments. The outbox then delivers it after commit to every
  instance of the service. Handlers MUST NOT call `IPermissionCache` directly. Same-service
  broadcast listeners MUST NOT use the durable inbox, because instances share one database.
- By default, a route requires an authenticated user with a tenant. Platform-only routes are an
  explicit, reviewed category open only to `user_type=platform` with no tenant. Signed-in routes are
  an explicit, reviewed category open to any valid signed-in user (any user type, with or without a
  tenant), for non-sensitive reference data such as lookups, with no permission check. Routes that
  need no authentication are an explicit, reviewed allow-list. A token whose identity is malformed (for
  example a platform user with a tenant) is rejected with 401.
- Every service MUST have a test that discovers all routes, calls each as a user with no roles (a
  tenant user for tenant routes, a platform user for platform routes), and expects 403 (allow-list
  excepted). Signed-in routes are instead called without a token and MUST answer 401. A route that
  is missing its permission check MUST fail CI. The gateway has no
  permission checks, so instead it MUST have a route-table test proving that every `/api/**` route
  requires a session and that every other route is on its reviewed list.
- Query responses MUST include boolean action flags (`canCreate`, `canEdit`, `canCancel`, ...) at
  screen and item level, combining permission with resource state. UIs show and enable controls
  only from these flags. The server still enforces every action.

Rationale: authorization stays with the service that owns the data, so Identity stays decoupled
from every service.

### VII. Tests Isolated from Development (NON-NEGOTIABLE)

- Tests MUST NOT touch the development Docker environment, its databases, broker, volumes or
  ports.
- Integration tests use Testcontainers with random ports and data on `tmpfs`, keep the Ryuk
  reaper enabled, and dispose containers in fixtures.
- End-to-end tests run in the separate compose project `e2e-test`, using only anonymous volumes or
  `tmpfs`. The runner MUST always execute `docker compose -p e2e-test down -v --remove-orphans`,
  whether the tests pass or fail. CI does the same in an `if: always()` step.
- After every test run, no containers or volumes labelled `com.docker.compose.project=e2e-test`
  or by Testcontainers may remain, and an automated check MUST verify this.
- Test stack: xUnit v3, Testcontainers (each integration test gets its own database), Wolverine
  tracked sessions for messaging, and Playwright for end-to-end tests. The domain is covered by
  plain unit tests with no infrastructure.

### VIII. Everything Runs in Docker

- Every runtime component runs as a container: services, gateway, both SPAs (nginx), databases,
  broker, observability stack and, from phase 4, Redis.
- Each service owns its `compose.yaml` (API plus its database). `deploy/compose.yaml` composes
  them with `include:` and the profiles `infra`, `apps`, `observability` and `cache`.
- Every container image MUST be pinned to an exact version tag: the component's full published
  release version plus its OS variant (e.g. `postgres:18.7-alpine3.24`,
  `rabbitmq:4.4.1-management-alpine`). `latest`, missing tags and floating tags (major-only,
  or major.minor where the project publishes patch releases) are forbidden.
- All image versions MUST be defined once, in `deploy/versions.env`, as full image references
  (`POSTGRES_IMAGE=postgres:18.7-alpine3.24`). Compose files reference them only through
  variables (`image: ${POSTGRES_IMAGE}`), and Dockerfiles only through build arguments supplied
  from the same file, with no default value. The .NET SDK image MUST match the SDK version
  pinned in `global.json`. The same component MUST
  run the same version everywhere: dev, e2e, CI and Testcontainers. Testcontainers reads the tag
  from `deploy/versions.env`.
- Upgrading an image is a deliberate change to `deploy/versions.env`, made through its own
  Spec Kit feature or as part of the feature that needs it.
- An automated image-pin check MUST fail CI if any compose file, Dockerfile or test fixture
  references an image that is not pinned through `deploy/versions.env`.

### IX. Code Without Comments

Source code MUST NOT contain comments of any kind. Intent is expressed through naming, small
focused types and tests. This applies to C#, TypeScript, HTML, SCSS, Dockerfiles, YAML, MSBuild
files and scripts. It is an authoring discipline checked in review. No comment-detection tooling
is built.

### X. No Attribution

Commits, pull requests, source files and documentation MUST NOT contain AI or tool attribution
lines (e.g. `Co-Authored-By`, session links, "Generated with" footers).

## Architecture Constraints

| Area | Decision |
|---|---|
| Purpose | Portfolio/learning project: polish over feature count |
| Services (v1) | YARP Gateway, Identity, Product, Inventory, Order, Payment (fake provider with configurable failure rate and latency) |
| Services (later) | Shipping → Notification → Reporting |
| Frontends | Two Angular SPAs with Angular Material, `backoffice` (tenant staff) and `storefront` (customers, tenant slug in the URL path `/shop/<tenant>/...`), each in its own nginx container behind the gateway. The gateway holds one confidential OpenIddict client per SPA (`backoffice-bff`, `storefront-bff`) |
| SPA auth | Backend for frontend (BFF). The gateway is a confidential OpenID Connect client and runs the authorization code flow with PKCE and a client secret. Browsers hold only the gateway's encrypted session cookie (`HttpOnly`, `Secure`, `SameSite=Strict`) and send an anti-forgery header on API calls. Tokens never reach the browser. Everything is served from one origin through the gateway. Identity's own login cookie is `SameSite=Lax`, because it must survive the redirect back from sign-in. 15-minute signed (not encrypted) access tokens whose audience is the requested API scopes, refresh tokens rotated with no reuse, security stamp re-checked at refresh, no immediate revocation |
| Request flow | The gateway checks the browser's session cookie (401) and forwards the session's access token as a bearer token. The service validates the token via cached JWKS, sets the tenant context, and the handler checks permissions (403). The tenant filter makes cross-tenant access 404 |
| User awareness | Identity publishes `TenantCreated`, `UserRegistered` and `UserDisabled`. Services keep a local user table and grant their admin role to a new tenant's first admin |
| Messaging | Wolverine with RabbitMQ transport, durable inbox and outbox. MassTransit and MediatR are not used. Each publishing service has one topic exchange (`<service>.events`), and the routing key is the event's explicit, versioned message identity. Each consuming service has one durable queue bound to the exact keys it handles, with no wildcards. Commands go directly to the target service's queue. Internal broadcasts keep their own per-service route. Each service has its own dead-letter queue (`<service>.dead-letters`), and unknown messages are dead-lettered. Exchanges, queues and bindings are defined in `deploy/infra/rabbitmq/topology.json` and loaded by a one-off topology step before services start. Every new publisher or consumer adds its entries there |
| Persistence | EF Core with PostgreSQL in every service. Marten is not used |
| Lookups | A fixed set of choices that is stored in a database or exposed by an API MUST come from the owning service's own lookup tables (`lookup_types`: id, code, name; `lookup_values`: id, code, name, lookup_type_id), not from enums or unchecked text. Enums used only inside code are allowed. Codes are permanent and are what APIs, tokens and messages carry; ids link rows inside the service. Lookups are global per service unless a feature needs tenant-specific values. Clients address a list by its type code. Shared lookup machinery lives in `BuildingBlocks.Lookups`; the lists belong to each service |
| Seed data | Each service defines in code, with fixed ids, the lookup data it needs to function, and seeds it on every start after migrations and before serving. Seeding adds missing rows and restores names, never deletes, and is safe to repeat and to run concurrently. The service refuses to start if a defined value is missing. Demo data is not lookup data |
| Sync vs async | Events by default. Consumers keep local read models (e.g. Order keeps product prices) |
| Wolverine code generation | Runtime generation (`TypeLoadMode.Dynamic`, `WolverineFx.RuntimeCompilation` in Debug only) in development and tests. Pre-generated, committed code (`TypeLoadMode.Static`) in production images, with a CI guard that regenerates and fails on any diff, and a CI smoke start in Static mode. This applies to every service project from its creation, first in feature 011 (identity-service-skeleton) |
| Background work | Wolverine scheduled and timeout messages. Hangfire is not used |
| Caching | Redis from phase 4 only, for HybridCache L2 on the catalog and gateway rate limiting |
| Resilience | Microsoft.Extensions.Http.Resilience (Polly v8) |
| API versioning | Routes carry no version segment. A breaking HTTP change gets a new route alongside the old one, and a breaking message change gets a new versioned message (principle II) |
| Observability | OpenTelemetry Collector → Prometheus, Tempo and Loki → Grafana. Serilog writes through OpenTelemetry |
| Repository | Monorepo. `src/services/<name>/` holds `<Name>.slnx`, `<Name>.Api`, `<Name>.Contracts`, `<Name>.Tests`, `Directory.Packages.props`, `Dockerfile` and `compose.yaml`. `src/building-blocks/`, `src/gateway/` and `src/web/{backoffice,storefront}`. `deploy/` for root compose and observability configuration. `tests/e2e/`. A root `InventoryAndOrder.slnx` exists for the IDE only |
| CI | GitHub Actions, one workflow per service with `paths:` filters. Packages are packed before services are built. The feed may move to GitHub Packages in the deployment phase |
| Runtime | .NET 10 / ASP.NET Core, Angular |

## Development Workflow & Quality Gates

- Every change, however small, goes through Spec Kit: `/speckit-specify` → (`/speckit-clarify`)
  → `/speckit-plan` → `/speckit-tasks` → (`/speckit-analyze`) → `/speckit-implement`. There are
  no ad-hoc edits outside a feature.
- Implementation starts only after the spec, plan and tasks have been reviewed by the project owner.
- Delivery follows phases: 1 Foundation (compose, gateway, identity, databases, messaging with
  inbox and outbox), 2 Core services (Product, Inventory, Order, each with its integration events
  and broker topology), 3 Business workflows (Payment, saga, compensation), 4 Infrastructure
  (Redis, observability, resilience), 5 Quality (unit, integration, end-to-end), 6 Deployment
  (CI/CD, later Kubernetes).
- A plan MUST include a Constitution Check that confirms compliance with every principle, or
  documents and justifies any deviation in its complexity tracking.
- Merge gates: build, unit tests, integration tests, the no-roles 403 route test (with its 401
  check for signed-in routes; the route-table test for the gateway), the test
  cleanup check and the image-pin check all pass for every affected service.
- Phases are split into features. Each feature has one spec, plan and tasks, and is delivered as
  many pull requests. `tasks.md` groups the tasks into numbered pull requests.
- Each pull request MUST be the smallest unit the project owner can follow and verify on its own,
  and MUST leave the system working. There is no line limit; size follows from scope.
- A pull request MUST NOT mix kinds of change. A database change, a command or route, a query,
  integration events with their broker topology, and a UI page each go in separate pull requests.
- Each pull request has its own branch from `master`, named `NNN-feature/NN-step`. The spec, plan
  and tasks go first, in their own pull request.
- Generated code that belongs to a pull request (Wolverine codegen, EF Core migrations) ships in
  that pull request as its own commit.

## Governance

This constitution supersedes all other practices in this repository. Plans, tasks and reviews
MUST verify compliance with it.

- Amendments are made only through `/speckit-constitution`, with the project owner's approval,
  and are recorded with a version bump and an updated amendment date.
- Versioning follows semantic versioning: MAJOR for removing or redefining principles, MINOR for
  new principles or materially expanded guidance, PATCH for clarifications.
- Any deviation from a principle MUST be justified in the feature plan's complexity tracking and
  approved by the project owner before implementation.

**Version**: 1.10.1 | **Ratified**: 2026-11-23 | **Last Amended**: 2026-12-11
