# ADR-0056: List state in the URL: one shell hook over the Table/Pagination contracts, TanStack Table inside the adapter

Accepted · frontend · 2026-12-21

## Context
- Review item 17 (#285, #290). Today each list page wires its own URL state: backoffice `components/Pager.tsx` (27 lines, own `PagedResult` copy, `search: { page }` drops every other param), `search.ts` (5), booking `ordersSearch`; demo inlines `navigate({ search: { ...search, page } })` and never wires `sort` to its `Table`.
- Stack: TanStack Router (`validateSearch`, search middlewares), TanStack Query (`keepPreviousData`), Zod 4 mini (ADR-0053), our `Table` (controlled `sort`/`onSortChange`) and `Pagination` contracts, react-aria adapter (ADR-0040). Server-side paging: `PagedResult` from `@moderato-dev/api`.
- Owner direction (2026-12-21, #290): don't reinvent tables; TanStack Table headless under our `Table` contract; its URL pattern for page, sort, filters; a small hook for lists outside a table.
- TanStack's own URL pattern (example `with-tanstack-router`, Table v9): a `useFilters(routeId)` hook; `navigate({ search: prev => clean({ ...prev, ...patch }), replace: true })`; sort or filter change → first page; defaults removed from the URL; debounced filter input. Router docs: Zod 4 schema straight in `validateSearch`, `.catch` so a bad URL never breaks the page, `stripSearchParams(defaults)` middleware.
- Sources (read 2026-12-21): Table example https://github.com/TanStack/table/tree/main/examples/react/with-tanstack-router ; Table v9 state guide https://tanstack.com/table/latest/docs/framework/react/guide/table-state ; Router search params https://tanstack.com/router/latest/docs/framework/react/guide/search-params ; nuqs adapters https://nuqs.dev/docs/adapters ; versions from npm (`@tanstack/react-table` 9.3.3, `nuqs` 2.10.3).

Options measured (gzip sizes: esbuild `--minify`, react and router external, 2026-12-21):

|Criterion|A shell `useListSearch` over contracts|B A + TanStack Table v9 in the adapter|C nuqs|D router only (today)|
|-|-|-|-|-|
|Lines per list page (HallsPage + sort)|~4 list lines; `Pager.tsx`, `search.ts` gone|same as A (pages don't see it)|~4, plus `NuqsAdapter` in the shell|~15 per page + `Pager` per feature|
|Bundle|~1 kB own code (estimate)|+9.6 kB (+12.2 kB if the store were not already loaded by the router)|+5.9 kB|0|
|Contract/adapter split|kept|kept: engine is adapter-internal|kept|kept|
|a11y|react-aria (`aria-sort`, grid keys)|same: TanStack is headless, react-aria still renders|same|same|
|Server-side paging|`list.pagination(data)` from `PagedResult`|`manualPagination/Sorting/Filtering`|own mapping|per page|
|Back/forward, shareable link|push for page/sort, replace while typing|same|yes|yes, if each page gets it right|
|Debounced filter|in the hook|in the hook|built-in throttle option|per page|
|Testability|memory history `?page=2&sort=name`|same + adapter tests|needs adapter in tests|per page|
|One obvious way (AI)|yes: one hook, one route schema|yes for pages; adapter is framework code|second URL system next to `validateSearch`|no: copied, already drifted|
|Maturity|our code on router APIs|v9.3.3 latest, v9 recent major (v8 for years)|TanStack Router adapter "experimental"|-|

## Decision
- **Route**: `validateSearch: listSearch(['name', 'capacity'], { sort: 'name' })` returns a Zod 4 mini object (page, pageSize, q, sort, direction; every field `z.catch` to its default) + `search: { middlewares: [stripSearchParams(listDefaults(...))] }`. Replaces the own `searchParam`/`defineSearch`/`stripDefaults`.
- **Page**: `const list = useListSearch(route)` from `@moderato-dev/shell`:
  - `list.query` → the query function (`listHalls(list.query)`), with `keepPreviousData`.
  - `list.table` → `{ sort, onSortChange }` spread on `<Table>`; sort change → page 1.
  - `list.pagination(data)` → `Pagination` props from `PagedResult`, or `null` for one page.
  - `list.isLoading(data)` → `Table`'s `isLoading`. A page beyond the last one (old bookmark, deleted rows) goes to the last page, replacing the history entry; until then the table loads, never "empty" (#436).
  - `list.setFilters(patch)` → page 1; text input debounced (300 ms) and `replace`; page and sort `push` (back/forward work).
  - Writes go through `navigate({ search: prev => … })`: other params stay.
- **Table engine**: the `ui-tailwind` `Table` adapter uses `@tanstack/react-table` v9 headless (`manual*` options, controlled `state` + `on*Change`, docs pattern; not the example's `baseAtoms` sync) and renders with react-aria. The contract stays `columns/rows/sort/onSortChange`: no TanStack types in pages. Client-side features (column visibility, resizing, client sort for small lists) are added to the contract when a story needs them (#342).
- Lists without a table (cards, search results) use the same hook without `list.table`.

Before/after (HallsPage, with sort by name/capacity as #342 asks):
```tsx
// before: route validateSearch: validatePageSearch (search.ts) + components/Pager.tsx
const { page } = useRouteSearch(route);
const { data, isPending } = useQuery({ ...listHalls(page), placeholderData: keepPreviousData });
<Table caption={…} columns={columns} rows={data?.items ?? []} … />   // sort: not wired
<Pager data={data} to={route.fullPath} />
// after: route validateSearch: listSearch(['name', 'capacity'], { sort: 'name' })
const list = useListSearch(route);
const { data } = useQuery({ ...listHalls(list.query), placeholderData: keepPreviousData });
<Table {...list.table} caption={…} columns={columns} rows={data?.items ?? []} … />
<Pagination {...list.pagination(data)} />
```

## Rejected
|Alternative|Why|
|-|-|
|TanStack Table types in the `Table` contract (`ColumnDef`, `SortingState` in pages)|Breaks the contract/adapter split (ADR-0040); a second adapter would inherit TanStack|
|nuqs with its TanStack Router adapter|Adapter is experimental; a second URL-state system next to `validateSearch`; +5.9 kB|
|Router only, no helper (D)|Copied per page and already wrong (`Pager` drops params, demo sort unwired)|
|Keep own `searchParam` parsers|Zod 4 mini is already loaded (ADR-0053) and the router takes it directly|
|`replace` for every change (as the TanStack example)|Back would skip pages and sorts; only typing replaces|

## Consequences
- Delete `Pager.tsx`, backoffice `search.ts`, `ordersSearch`, shell `searchParam`/`defineSearch`/`stripDefaults`: breaking for preview apps (upgrade guide line).
- `@tanstack/react-table` becomes a dependency of `ui-tailwind`, kept external to its `dist`: the 12 kB adapter budget (ADR-0027) holds; apps pay ~9.6 kB gzip where a `Table` is used.
- With server-side lists, TanStack Table mostly holds state today; its value comes with client-side features. Revisit the engine if #342 needs none of them.
- Skills (`new-feature` list page), Banking snippet and the Ticketing list pages move to `useListSearch` (#342).
