# State and data

|State|Where|
|-|-|
|Server data|TanStack Query, through `@moderato-dev/api`|
|Filters, sort, paging, tab|URL: typed search params (`listSearch`, `defineSearch`)|
|Other|Local component state|
|Global store|Only if truly needed|

## API layer (`@moderato-dev/api`, source `src/js/packages/api/src`)
- Types come from the host's committed OpenAPI document: `moderato-api generate --input <doc> --output src/api/schema.gen.ts`; `moderato-api check` (same args) fails when the file is out of date; `build` runs it. Also types the HTTP `QUERY` verb.
- `createApi<paths>({ baseUrl })` returns `get/post/put/patch/delete/query` that give the 2xx data or throw `ApiProblem`. In apps use the shell's instance: `appApi<paths>()` (created after startup).
- Every call sends `X-CSRF: 1`; every POST an `Idempotency-Key` (one per `mutate`, kept across retries); `ifMatch` sets `If-Match`.
- ETag: responses with an `ETag` carry it on the data (`etagOf(data)`); pass the data (or a version number) as `ifMatch` on update. `queryScope` keeps it through TanStack Query.
- `ApiProblem` (`kind`: `validation | unauthorized | forbidden | business | server | network`; `status`, `detail`, `code`, `messageKey`, `parameters`, `traceId`, `fieldErrors`, `isNotFound`, `isConcurrencyConflict`: code `concurrency.*`, never the status alone, since a `StateConflictError` is also 409). `isApiProblem(e)` narrows.
- Paging: `PagedResult<T>`, `PageRequest` (1-based, default 25, max 100), `normalizePageRequest`, `pageRange`, `paginationOf` (props for `Pagination`).

## Query keys and hooks
```ts
// src/js/features/features-demo/src/api/index.ts
export const api = appApi<paths>();
export const demoQueries = queryScope(api, 'demo');   // keys: ['demo'], ['demo', name], ['demo', name, init]
export const listDemo = ({ page, pageSize, q }: DemoSearch) =>
  demoQueries.get('list', '/api/demo', { params: { query: { page, pageSize, ...(q ? { search: q } : {}) } } });
export const getDemo = (id: string) => demoQueries.get('detail', '/api/demo/{id}', { params: { path: { id } } });
```
```ts
const { data } = useQuery({ ...listDemo(search), placeholderData: keepPreviousData });   // DemoListPage
const { data } = useSuspenseQuery(getDemo(id));                                            // DemoDetailPage
```
- Spread to override (`{ ...listDemo(s), staleTime: 30_000 }`); route loaders prefetch with `queryClient.query({ ...opts, staleTime: 'static' })`.
- Mutation (`src/js/packages/api/test/query.test.tsx`): typed variables, invalidation of related keys, one Idempotency-Key per `mutate`:
```ts
const create = useApiMutation(api, 'post', '/banking/customers/{customerId}/accounts', { invalidates: [accounts.all()] });
await create.mutateAsync({ params: { path: { customerId: 42 } }, body: { name: 'Holiday' } });
```
  `setData: (data, variables) => queryKey` stores the returned data (ETag included) under a key; PUT/PATCH/DELETE take `ifMatch`.
- Tables use offset paging with the page in the URL.
- Performance: lazy routes per page, size budget failing CI (`size-budget.json`, `pnpm size`), Core Web Vitals to telemetry.
