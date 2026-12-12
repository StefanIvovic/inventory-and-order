# Contract: `app-data-table`

What a page gives the shared table, and what it gets back. Names are the planned ones; the shapes are fixed by this contract.

## Inputs

| Input | Type | Required | Meaning |
|---|---|---|---|
| `source` | `DataSource<TFilters, TItem>` | yes | `load(request, options): Observable<DataPage<TItem>>` |
| `noun` | string | yes | plural noun for default texts ("users") |
| `searchLabel` | string | no | label of the search box; no label means no search box |
| `defaults` | `TFilters` | yes | the filters Clear filters returns to |
| `prepare` | `Observable<unknown>` | no | loaded with the first page; its failure is the table's failure |
| `appearance` | `'page' \| 'dialog'` | no | `page` (default) uses the 033 cards; `dialog` fits a dialog |
| `emptyText`, `loadingLabel`, `noAccessText`, `errorText`, `rangeNoun` | string | no | override one default text |

## Two-way bindings

| Model | Type | Meaning |
|---|---|---|
| `filters` | `TFilters` | the page's filter values; any change restarts at page 1 |
| `search` | string | the applied search text; changes on Enter or the search button only |

## Content

- `<ng-template appColumn="key" header="Header" let-row>…</ng-template>`: one column, in order. With no template content, the cell shows `row[key]`.
- `<ng-template appActions let-row>…</ng-template>`: the actions column, last, headed "Actions".
- `<ng-container filters>…</ng-container>`: filter fields placed after the search box.

## Methods

| Method | Effect |
|---|---|
| `restart()` | page 1, total asked again, cache cleared |
| `reload()` | the current page again, cache cleared |

## Types

```ts
interface DataRequest<TFilters> { q: string; filters: TFilters; size: number; after: string | null; includeTotal: boolean }
interface DataPage<TItem> { items: TItem[]; nextCursor: string | null; total?: number | null }
interface DataSource<TFilters, TItem> {
  load(request: DataRequest<TFilters>, options: { background: boolean }): Observable<DataPage<TItem>>;
}
```

## Behavior

The spec's user stories 1–5 and FR-001–FR-013. Page sizes 10/25/50, default 25. Range "51–100 of 1,234 users" (thousands separator, `en-US`).

## Kept from today

`data-filter="q"` and `data-filter="size"` stay on the search box and size select, and the `.filters-card`, `.filters`, `.list-card`, `.state` and `.paging` classes stay, so the e2e selectors and screenshots keep working.
