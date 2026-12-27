# Frontend architecture

## Packages
|Package|Role|
|-|-|
|`@moderato-dev/ui-contracts`|Component props/events, layout primitives, messages; no styling. `/components`: what features render; `/vite`: `moderatoUi`, binds them|
|`@moderato-dev/ui-tailwind`|Adapter implementing every contract (native HTML + React Aria, BEM CSS modules on tokens); another adapter replaces it|
|`@moderato-dev/ui-markdown-contracts` + `ui-markdown`|Optional UI module: `Markdown`, `MarkdownEditor`, `Mermaid`, `TemplateField`, `HtmlPreview` ([ui-and-styling.md](ui-and-styling.md#ui-modules))|
|`@moderato-dev/module-audit`|The audit log screen of the audit module ([page](../../../../moderato-dotnet/skills/packages/references/Moderato.Modules.Audit.md#screen))|
|`@moderato-dev/account`|The [sign-in pages](sign-in-pages.md): a second bundle at `/account`, without shell or features|
|`@moderato-dev/shell`|`startApp`, runtime config, BFF auth, providers, `rootRoute`, `defineFeature`, errors, forms glue, URL state, telemetry; `/testing`: `testApp`|
|`@moderato-dev/api`|`createApiFetch`, `ifMatch`, `ApiProblem`, `queryScope`, `useApiMutation`, paging; CLI `moderato-api`|
|`@moderato-dev/i18n`|ICU runtime, `defineNamespace`, typed keys; CLI `moderato-i18n`; `/vite` plugin|
|`@moderato-dev/eslint-config`, `tsconfig`, `size-budget`|`moderato({ role })`, `app.json`/`library.json`, `moderato-size`|
|`@moderato-dev/module-<module>`|The screens of a framework module, such as `module-tenants` and `module-identity`: its feature, messages and blocks for the layout ([page](../../../../moderato-dotnet/skills/packages/references/Moderato.Modules.Tenants.md#screens))|
|`@moderato-dev/generators`|`registerModeratoGenerators(plop, fixed?)`: the `moderato-feature` generator|
|`@<app>/features-<name>`|A feature package (generated); exports a `Feature` and its i18n namespace|
|`src/web/app`|Thin app: adapter, shell, features list, layout|

Source of truth: `src/web/packages/*/src`.

## The generated app (`dotnet new moderato-app`, `templates/app`)
```
package.json  pnpm-workspace.yaml  turbo.json  .npmrc  turbo/generators/config.ts
src/web/app/   index.html vite.config.ts size-budget.json
  src/  main.tsx router.ts features.ts home.tsx Layout.tsx i18n.ts ui.gen.ts locales/{en,nl}.json
  test/ setup.ts (MSW, tests only) app.test.tsx
src/web/e2e/   Playwright flows: areas.json, tests/<feature>/ + tests/shared/ (frontend-testing)
src/web/api/   @<app>/api: the API client, generated (below)
src/web/features/<name>/   one package per feature (generated)
src/web/shared/ @<app>/shared: values more than one feature needs (add when needed)
```
- Root scripts: `build lint typecheck test size` (turbo), `format` · `format:check` (Prettier), `gen:feature` (output formatted with the app's Prettier), `api:generate`, `api:check`.
- `api:generate` / `api:check`: `moderato-api` on the module documents in `src/<App>.Host/openapi/` (written by `dotnet build`, committed; the combined `<App>.Host.json` is not read) into `src/web/api/src`; its `build` runs the check and the turbo `build` task lists the documents as an input, so a changed one re-runs it. Run `dotnet build` before the first `pnpm build`.
- Flow: `dotnet build` → OpenAPI document per module → `pnpm api:generate` → `src/web/api` → `import … from '@<app>/api/<module>'`. After generating (module = its name in kebab-case; `linguist-generated`):
```
src/web/api/src/
  catalog/catalog.ts     one fetch function per operationId
  catalog/queries.ts     catalogQueries scope; getPerformanceQuery(id) (GET, QUERY) · cancelPerformanceMutation(id, request?) (POST, PUT, PATCH, DELETE)
  catalog/index.ts       @<app>/api/catalog
  catalog/model/         one file per model of the module, exported by @<app>/api/catalog; two modules may use one name
  fetch.ts               the shell's appFetch
```
- Dev: `pnpm --filter @<app>/web dev`; Vite proxies `/api` and `/bff` to `https://localhost:7180`. Production: the host serves `src/web/app/dist` (`Moderato:Frontend:Path`).
- Runtime config: the host serves `/config.json` (`environment`, `tenantPath`, `unitPaths`; ADR-0054), no file in the app; `public/config.json` only for a frontend on another origin (`apiBaseUrl`) or for `telemetryEndpoint` / `auditTraceUrl` (only those keys; the host merges it).

## New feature
```bash
pnpm gen:feature --args customer-notes Notes   # (name, backend module) creates src/web/features/customer-notes
                                               # + src/web/e2e/tests/customer-notes/ (spec, actions, pages/) and its areas.json entry
```
The feature imports its queries from `@<app>/api/<Module in kebab-case>`: it builds once the module's document holds the operations it uses (`dotnet build`, then `pnpm api:generate`).
Then by hand (the generator prints them):
1. `package.json` of `src/web/app`: `"@<app>/features-customer-notes": "workspace:*"`; `pnpm install`.
2. `src/web/app/src/features.ts`: import `customerNotesFeature`, `customerNotesMessages`; add them to `features` and `featureMessages` (at the `// features:` markers).
3. The starter pages call `list<Name>Query` (search, paging) and `get<Item>Query`: `dotnet new moderato-feature --kind query` (`List<Name>`) and `--kind get` (`Get<Item>`, the feature name in the singular); rewrite the pages against the real operations, `pnpm --filter @<app>/features-customer-notes generate` after a locale change (message types); permission `notes.customer-notes.list` (of `--kind query`) guards the navigation entry.
4. Make the generated tests pass for the real pages (unit and end-to-end: a page object per page, `testId` on actions and state), translate `nl`.

## Feature layout (generated; `src/web/packages/generators/src/feature/`)
```
customer-notes/      (src/web/features/)
  src/
    queries.ts                     the list query: URL state (`?q=` → `Search`) → listCustomerNotesQuery, and getCustomerNoteQuery (from @<app>/api/notes)
    locales/{en,nl,fr,de}.json     base language en; messages.gen.ts is generated
    i18n.ts  routes.ts  index.ts   (namespace · lazy routes with their URL state · public surface)
    pages/CustomerNotesListPage/   1 folder per page: CustomerNotesListPage.tsx + its parts + CustomerNotesListPage.test.tsx (uses testApp)
    pages/CustomerNotesDetailPage/ one item at `/customer-notes/$id`, opened from the list
    components/                    parts used by > 1 page: add when needed · <Thing>StateBadge.tsx (below)
    lib/                           constants.ts (intervals, currency): add when needed
  test/setup.ts  test/app.tsx      shared test setup · the feature in a test app on a fake backend (`renderAt`)
```
Folder rule: what changes together sits together. A page folder holds the page, the parts only it uses and its test; one test per page, beside it.
An own component only when it is used twice or has its own state: a select that only loads its options stays in the form, the query beside it (`CreateDiscountCodeForm`). One component per file (lint `moderato/one-component`); the file name says what the user sees (aim for ≤ 60 lines a part; at 150 `max-lines` fails). Numbers have a name (HTTP status: `httpStatus.conflict` from `@moderato-dev/api`); only -1, 0, 1, 2 and array indexes stay bare (lint `no-magic-numbers`; tests and stories exempt). A long form keeps its Zod schema beside it (`createHallSchema.ts`):

|Suffix|What the user sees|Contracts used|
|-|-|-|
|`…Page`|A route: header + its parts (`OrderPage`)|`PageHeader`, `Stack`|
|`…Form`|Fields + submit; owns its mutation and error alert (`BuyerForm`)|`useSchemaForm`, `SchemaForm`, `FormField`|
|`…Dialog`|A button + the modal it opens to confirm or enter something (`CancelOrderDialog`)|`Dialog`, `Button`|
|`…Table`|Rows of one list (`OrderLinesTable`)|`Table`|
|`…Alert`|A message about the state of the page (`OrderStatusAlert`)|`Alert`|
|`…Section`|A titled block without a submit: read-only data or one action (`OrderPriceSection`)|`Card`, `DescriptionList`|
Shared helpers live in the packages, never copied per feature: `useFormat().money` (i18n), `FormProblem` (shell), `pollWhile`, `defaultPageSize` (api). An app value two features need (currency, the pattern of a code) → `src/web/shared` (`@<app>/shared`, add when needed: hand-written, values only, no components). A limit the backend enforces and the page shows comes with the response (`seatMap.maxSeatsPerOrder`), not as a copied number.
`package.json` scripts: `generate`, `build` (= `moderato-i18n check` + `tsc`), `lint` (= eslint + `moderato-i18n validate`), `typecheck`, `test`.

## Routing
- `rootRoute` (shell) renders the app layout around an `<Outlet />`, with the not-found page. Features hang routes under it; the app mounts them.
```ts
// src/web/features/demo/src/routes.ts
const demoSearch = listSearch();   // sortable once the API sorts: listSearch(['Name'], { sort: 'Name' })
export const demoListRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'demo',
  ...urlState(demoSearch),   // validateSearch + defaults left out of the URL
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.query({ ...listDemo(deps), staleTime: 'static' }),
  component: lazyPage(() => import('./pages/DemoListPage/DemoListPage.js'), 'DemoListPage'),
});
```
```ts
// src/web/features/demo/src/index.ts
export const demoFeature = defineFeature({
  id: 'demo',
  routes: [demoListRoute, demoDetailRoute],
  navigation: [{ label: 'Demo', to: '/demo', permission: 'demo.read' }],
});
```
One of several permissions is enough: `permission: (granted) => …`. A right a user can also have on one unit: `isAllowed: () => Promise<boolean>` asks the API when `permission` says no.
```ts
// src/web/playground/src/router.ts
export const routeTree = rootRoute.addChildren(routesOf(features));
export const router = createAppRouter(routeTree, queryClient);
```
- Pages are lazy (`lazyPage` of the shell, never `lazyRouteComponent`: that one reloads the tab by itself after a deploy; in the feature's `routes.ts`): one chunk per page, loaded when the user shows intent (hover or focus on a link: `createAppRouter` sets `defaultPreload: 'intent'`) with the route's loader data. The size budget guards both: `index-*.js` is the startup chunk, `{ "files": "dist/assets/*Page-*.js", "maxGzipKb": 5, "each": true }` fails when a page is not split off (no match) or grows (without `each` the limit is for the sum). `pnpm test` in `src/web/app` needs the features built (they are imported through `dist`; turbo orders it, `pnpm --filter <web> test` alone does not). `useNavigation(features)` lists entries the user has the permission for; the API enforces regardless.
- Pages read URL state with `useRouteSearch(route)` / `useRouteParams(route)` (typed without a registered router); a list page with `useListSearch(route)` (shell).

## Micro-frontends
- Real micro-frontends → every package with a React context or the UI binding is a shared singleton (`react`, `react-dom`, `ui-contracts` with `/components` and the adapter, `shell`, `i18n`, TanStack Query and Router), through an import map by default, Module Federation only for version negotiation (ADR-0040); until then feature packages, keep switching easy. Keep typing; mind versioning; React only.

## State badge per state
A state shown as a badge is one component, `components/<Thing>StateBadge.tsx`: the colour map (typed `Record<State, StatusKind>`, so a new API state without a colour does not compile), the text and the test id `<thing>-status-<State>` together. No loose `…StateKind` map; pages render `<PaymentStateBadge state={p.state} />`.
```tsx
const kinds: Record<State, StatusKind> = { Pending: 'waiting', Succeeded: 'done', Failed: 'failed', Cancelled: 'inactive', Refunded: 'inactive' };

export function PaymentStateBadge({ state }: { state: State }) {
  const { t } = useTranslation('backoffice');
  return <StatusBadge kind={kinds[state]} testId={`payment-status-${state}`}>{t(`payments.state.${state}`)}</StatusBadge>;
}
```
