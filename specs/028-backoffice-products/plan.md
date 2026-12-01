# Implementation Plan: Backoffice Products and Currencies Pages

**Branch**: `028-backoffice-products` | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/028-backoffice-products/spec.md`

## Summary

Two lazily loaded backoffice pages on top of 027's API, through the gateway's `/api/product`:

- **Products**:
  - the Tenants page's paging, copied, plus a status filter using the existing `app-lookup-select` against Product's `product-status` lookup;
  - search on Enter or the button only;
  - a create and edit dialog whose currency picker comes from the tenant's list, with the default preselected;
  - Archive (confirmed) and Restore per row, and every action gated by the API's flags.
- **Currencies**: the tenant's list, with add, make default and remove (confirmed), gated by the flags.
- **Shell**: two navigation entries for tenant staff.
- **Lookups client**: `LookupsApi.values` gains a `service` argument.
- **No server changes.**

## Technical Context

**Language/Version**: TypeScript, Angular 22 (signals, signal forms), Angular Material

**Primary Dependencies**: the existing backoffice code: the session, the loading interceptor, `LookupsApi`, `app-lookup-select`, `ConfirmDialog` and `problemOf`

**Storage**: none

**Testing**: Vitest in the Node image (page, dialog and API specs), and a Playwright e2e spec in `e2e-test`

**Target Platform**: browsers, through the gateway

**Project Type**: web frontend (the backoffice SPA)

**Performance Goals**: both pages lazily loaded; the initial bundle stays under the 500 kB warning

**Constraints**:
- the owner's rules: explicit search; the UI holds no lists; flags decide what's shown
- constitution VI: action flags
- constitution VII: e2e only in `e2e-test`
- constitution IX: no comments

**Scale/Scope**: about 10 new files under `src/app/products` and `src/app/currencies`, with their specs; changes to `app.routes.ts`, `shell.ts` and `lookups-api.ts`; one e2e spec

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Status | Notes |
|---|---|---|
| I. Independently deployable | ✅ | Only the backoffice changes, and it builds from its own folder |
| II–V. Packages, handlers, transactions, tenancy | N/A | Frontend only: no server, contract or package change |
| VI. Authorization | ✅ | The UI shows controls only from the API's flags; the server still enforces every action; a 403 shows "no access" |
| VII. Tests isolated | ✅ | Unit tests in the Node image; e2e in `e2e-test`; the dev stack is only read |
| VIII. Docker | ✅ | No new image |
| IX, X | ✅ | No comments, no attribution |
| Lookups | ✅ | Status names come from Product's lookup through the API; currencies come from the tenant's list |

**Gate: PASS.** **Post-design re-check**: PASS.

## Project Structure

### Documentation

```text
specs/028-backoffice-products/
├── plan.md, research.md, data-model.md, quickstart.md
└── tasks.md
```

The API contract is 027's `contracts/http.md`; nothing new.

### Source Code

```text
src/web/backoffice/src/app/
├── app.routes.ts                       + products, currencies (lazy)
├── shell/shell.ts (+ spec)             staff entries + Products, Currencies
├── lookups/lookups-api.ts (+ spec)     values(typeCode, options, service)
├── products/
│   ├── products-api.ts (+ spec)
│   ├── products-page.ts (+ spec)
│   └── product-dialog.ts (+ spec)
└── currencies/
    ├── currencies-api.ts (+ spec)
    ├── currencies-page.ts (+ spec)
    └── add-currency-dialog.ts (+ spec)

tests/e2e/specs/backoffice-products.spec.ts
```

**Structure Decision**: one folder per page, as `tenants/` and `users/`.

## Complexity Tracking

No deviations.
