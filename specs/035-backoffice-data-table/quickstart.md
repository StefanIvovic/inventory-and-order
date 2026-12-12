# Quickstart: Shared backoffice data table

How to prove the feature works. Test commands are in the README under "Tests". Tests never touch the dev stack.

## Service PRs (02–04)

```powershell
./scripts/test.ps1 -Suite Identity
./scripts/test.ps1 -Suite Product
./scripts/test.ps1 -Suite Inventory
```

Each suite passes, including the no-roles route test. New tests prove, per [contracts/list-routes.md](contracts/list-routes.md):

- `/staff?includeTotal=true` returns `total` equal to the number of matching staff, with and without `q` and `role`, across pages; without `includeTotal` there is no `total` field.
- `/currencies` pages by code with `size` and `after`, finds by code or name prefix ignoring case, returns `total` on request and `defaultCurrency` always, rejects a bad cursor with 422 `invalid-cursor` and a size outside 1–100 with 422.
- History entries filter by `q`, `kind` and `reason`, reject unknown codes with 422, and return `total` on request.

## Table PR (05)

Run the backoffice unit tests in the Node image. The `app-data-table` and `KeysetPager` tests cover every acceptance scenario of user stories 1–3 and 5 with a fake source: page sizes, range and total, cache on Previous, background prefetch, stale response ignored, invalid cursor restarts, empty state with Clear filters, no-access, error with Try again, `prepare` failure, dialog appearance. `app-lookup-select` tests cover the `source` input.

## Pages PR (06)

1. Backoffice unit tests pass in the Node image; the old per-page paging tests are gone and each page's tests cover only its columns, filters, texts and actions.
2. `./scripts/e2e.ps1` passes, including `design-system.spec.ts` with the current Users and Stock pictures (no `-UpdateSnapshots`).
3. Line count: the eight table files together have under 1,264 lines (half of 2,527).
4. By hand on the dev stack (after `./scripts/dev.ps1 up` rebuilds it), signed in as the demo admin from `deploy/dev.env`, on Users, Tenants (platform admin), Products, Currencies, Warehouses, Stock, each Access tab and a stock history dialog:
   - typing in search sends nothing until Enter or the search button;
   - rows per page 10/25/50, range with total, Previous and Next;
   - a filter that matches nothing shows the empty message and Clear filters;
   - every row action still works and the table shows the change;
   - Create product still offers every currency and starts on the default.
