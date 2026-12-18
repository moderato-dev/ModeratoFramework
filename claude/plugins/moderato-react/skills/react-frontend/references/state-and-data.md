# State and data

|State|Where|
|-|-|
|Server data|TanStack Query, through `@moderato-dev/api`|
|Filters, sort, paging, tab|URL: typed search params (`listSearch`, `defineSearch`)|
|Other|Local component state|
|Global store|Only if truly needed|

## API layer (`@moderato-dev/api`, source `src/js/packages/api/src`)
- Types come from the host's committed OpenAPI document: `moderato-api generate --input <doc> [--tags <Module>] --output src/api/generated` writes one typed function per `operationId`, HTTP `QUERY` included; `moderato-api check` (same args) fails when the folder is out of date; `build` runs it. Import from `./generated`, never read or edit it; `orval` is a devDependency of every package that generates.
- The generated client (ADR-0048) calls `apiFetch`, the mutator of `@moderato-dev/api`: `createApiFetch({ baseUrl })`; in apps use the shell's `appFetch` (created after startup). It returns the 2xx body (`undefined` for 204) or throws `ApiProblem`; an aborted request throws its `AbortError` and is not reported.
- Every call sends `X-CSRF: 1`; every POST an `Idempotency-Key` (`init.idempotencyKey` sets it on any method; `useApiMutation` keeps one per `mutate` variables object across retries and re-submits). Pass a new variables object per intended action and never change it in place: the key belongs to the object (reuse replays the first response, in-place change gets a 422).
- Concurrency: `ifMatch(data)` (or a version number) returns `{ headers: { 'If-Match': '"<version>"' } }` from the `version` in the body, no ETag is kept on the data: `updatePriceList(id, body, ifMatch(performance))`.
- `ApiProblem` (`kind`: `validation | unauthorized | forbidden | business | server | network`; `status`, `detail`, `code`, `messageKey`, `parameters`, `traceId`, `fieldErrors`, `isNotFound`, `isConcurrencyConflict`: code `concurrency.*`, never the status alone, since a `StateConflictError` is also 409). `isApiProblem(e)` narrows.
- Paging: `PagedResult<T>`, `PageRequest` (1-based, default 25, max 100), `normalizePageRequest`, `pageRange`, `paginationOf` (props for `Pagination`).

## Query keys and hooks
```ts
// src/js/features/features-demo/src/api/index.ts: `listDemoRequest`, `getDemoRequest` = generated functions (S3 of #44)
export const demoQueries = queryScope('demo');   // keys: ['demo'], ['demo', name], ['demo', name, ...keyArgs]
export const listDemo = (search: DemoSearch) =>
  demoQueries.queryOptions('list', (init) => listDemoRequest(search, init), [search]);   // init carries the abort signal; keyArgs (required) = every argument of the request
export const getDemo = (id: string) => demoQueries.queryOptions('detail', (init) => getDemoRequest(id, init), [id]);
```
```ts
const { data } = useQuery({ ...listDemo(search), placeholderData: keepPreviousData });   // DemoListPage
const { data } = useSuspenseQuery(getDemo(id));                                            // DemoDetailPage
```
- Spread to override (`{ ...listDemo(s), staleTime: 30_000 }`); route loaders prefetch with `queryClient.query({ ...opts, staleTime: 'static' })`.
- Mutation (`src/js/packages/api/test/query.test.tsx`): invalidation of related keys, one Idempotency-Key per `mutate`:
```ts
const create = useApiMutation((v: { name: string }, init) => openAccount(v, init), { invalidates: [accounts.all()] });
await create.mutateAsync({ name: 'Holiday' });
```
  `setData: (data, variables) => queryKey` stores the returned data under a key.
- Tables use offset paging with the page in the URL.
- Performance: lazy routes per page, size budget failing CI (`size-budget.json`, `pnpm size`), Core Web Vitals to telemetry.
