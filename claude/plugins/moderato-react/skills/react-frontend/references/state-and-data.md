# State and data

|State|Where|
|-|-|
|Server data|TanStack Query, through `@moderato-dev/api`|
|Filters, sort, paging, tab|URL: `listSearch` route schema + `useListSearch(route)` (shell); a tab: own Zod mini `validateSearch`|
|Record open in a `SidePanel`|URL: `useSidePanel('hall')` (shell)|
|Other|Local component state|
|Global store|Only if truly needed|

## API layer (`@moderato-dev/api`, source `src/web/packages/api/src`)
- Types come from the committed OpenAPI documents of the host's modules: `moderato-api generate --input <Host>/openapi --output src` (in `src/web/api`, `pnpm api:generate`) writes per module one typed function per `operationId` (HTTP `QUERY` included), query and mutation options, and the module's `model/`; `moderato-api check` (same args) fails when the folder is out of date; `build` runs it. Import from `@<app>/api/<module>`, never read or edit it; `orval` is a devDependency of `src/web/api`.
- The generated client (ADR-0048) calls `apiFetch`, the mutator of `@moderato-dev/api`: `createApiFetch({ baseUrl })`; in apps use the shell's `appFetch` (created after startup). It returns the 2xx body (`undefined` for 204) or throws `ApiProblem`; an aborted request throws its `AbortError` and is not reported.
- `onUploadProgress` in the init tells how many bytes of a `Blob` body are sent; for files use `FileUploadField`.
- Every call sends `X-CSRF: 1`; every POST an `Idempotency-Key` (sent quoted; `init.idempotencyKey`, without quotes, sets it on any method). `useApiMutation` chooses the key, a form does nothing for it: pressing again while the answer is unknown (network, 5xx, 401, 429) with the same request (method, URL, body) is the same attempt, same key, so the server repeats its answer; a changed request, a success or another 4xx starts a new attempt.
- Concurrency: `ifMatch(data)` (or a version number) returns `{ headers: { 'If-Match': '"<version>"' } }` from the `version` in the body, no ETag is kept on the data: `updatePriceList(id, body, ifMatch(performance))`.
- `ApiProblem` (`kind`: `validation | unauthorized | forbidden | business | server | network`; `status`, `detail`, `code`, `messageKey`, `parameters`, `traceId`, `fieldErrors` (camelCase field name → `{ messageKey, parameters, detail }`; also of a business rule), `isNotFound`, `isConcurrencyConflict`: code `concurrency.*`, never the status alone, since a `StateConflictError` is also 409). `isApiProblem(e)` narrows.
- Compare `status` with `httpStatus` (`httpStatus.conflict`, `.notFound`, ...) from `@moderato-dev/api`; never a local `const httpX = 409`.
- Paging: `PagedResult<T>`, `PageRequest` (1-based, default 25, max 100), `normalizePageRequest`, `pageRange`, `paginationOf` (props for `Pagination`).

## Query keys and hooks
Generated per module (`<module>/queries.ts`, one scope per module, so one cache entry per call):
```ts
export const catalogQueries = queryScope('catalog');   // keys: ['catalog'], ['catalog', name], ['catalog', name, ...args]
export const getPerformanceQuery = (performanceId: string) =>   // GET and QUERY: every argument is part of the key
  catalogQueries.queryOptions('getPerformance', (init) => getPerformance(performanceId, init), [performanceId]);
export const setPriceListMutation = (performanceId: string, request?: ApiRequestInit) =>   // path parameters bound at hook time
  catalogQueries.mutationOptions('setPriceList', (setPriceListRequest: SetPriceListRequest, init) =>   // variables = the body
    setPriceList(performanceId, setPriceListRequest, { ...request, ...init }),
  );
```
A feature composes them only where it adds something (`src/web/features/demo/src/api/index.ts`):
```ts
export const listDemo = (search: ListQuery) =>   // ListQuery from the shell
  listDemoQuery({ page: search.page, pageSize: search.pageSize, ...(search.q ? { search: search.q } : {}) });
```
```ts
const { data } = useQuery({ ...listDemo(list.query), placeholderData: keepPreviousData });   // DemoListPage: list = useListSearch(route)
const { data } = useSuspenseQuery(getDemo(id));                                            // DemoDetailPage
```
- Spread to override (`{ ...listDemo(s), staleTime: 30_000 }`); route loaders prefetch with `queryClient.query({ ...opts, staleTime: 'static' })`.
- Mutation (`src/web/packages/api/test/query.test.tsx`): invalidation of related keys, one Idempotency-Key per attempt (`attempts.test.tsx`):
```ts
const save = useApiMutation(setPriceListMutation(performance.performanceId, ifMatch(performance)), { invalidates: [catalogQueries.all()] });
save.mutate({ prices }, { onSuccess });   // no body: cancel.mutate({}) (ApiNoBody)
// Show every failure: <FormProblem error={save.error} /> (forms-and-errors)
```
  The path parameter differs per row (a list action): pass a function, `useApiMutation((v: { id: string }, init) => deactivateDiscountCode(v.id, init))`.
  `setData: (data, variables) => queryKey` stores the returned data under a key.
- Tables use offset paging, server-side sort and filters, all in the URL through `useListSearch` (never a hand-written `navigate({ search })` or a `Pager` per feature); page size `defaultPageSize` (25) or `maxPageSize` (100) from `@moderato-dev/api`, never a literal. Sort: the query function sends `Sort: query.sort, Direction: sortDirectionOf(query.direction)` (`@moderato-dev/api`; the backend side: `dotnet-backend` data-access.md). Never filter a page of rows in the browser (rows past the page size disappear unnoticed): filter in the query (`findPerformancesQuery({ state: 'OnSale', page, pageSize })`).
- Polling: `refetchInterval: pollWhile((order) => order?.state === 'AwaitingPayment', orderPollInterval)` (`@moderato-dev/api`) stops when the state moves on; every interval is a named constant in the feature's `lib/constants.ts`.
- Performance: lazy routes per page, size budget failing CI (`size-budget.json`, `pnpm size`; `initial`: what `dist/index.html` loads first; `each`: per file; `optional`: no match passes, for the page chunks a new app lacks), Core Web Vitals to telemetry. First load over 200 kB: load less at the start, never raise the limit. Next to the pages, the API client of a rarely opened feature can wait too: `const { findUsers } = await loadFile(() => import('./queries.js'))` in the route's loader; filter values the search schema needs stay in `lib/`.
