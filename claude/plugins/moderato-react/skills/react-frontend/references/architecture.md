# Frontend architecture

## Packages
|Package|Role|
|-|-|
|`@moderato-dev/ui-contracts`|Component props/events, layout primitives, messages; no styling|
|`@moderato-dev/ui-tailwind`|Adapter implementing every contract (native HTML + React Aria, BEM CSS modules on tokens); another adapter replaces it|
|`@moderato-dev/shell`|`startApp`, runtime config, BFF auth, providers, `rootRoute`, `defineFeature`, errors, forms glue, URL state, telemetry; `/testing`: `testApp`|
|`@moderato-dev/api`|`createApi`, `ApiProblem`, `queryScope`, `useApiMutation`, paging; CLI `moderato-api`|
|`@moderato-dev/i18n`|ICU runtime, `defineNamespace`, typed keys; CLI `moderato-i18n`; `/vite` plugin|
|`@moderato-dev/eslint-config`, `tsconfig`, `size-budget`|`moderato({ role })`, `app.json`/`library.json`, `moderato-size`|
|`@moderato-dev/generators`|`registerModeratoGenerators(plop, fixed?)`: the `moderato-feature` generator|
|`@<app>/features-<name>`|A feature package (generated); exports a `Feature` and its i18n namespace|
|`apps/web`|Thin app: adapter, shell, features list, layout|

Source of truth: `src/js/packages/*/src`.

## The generated app (`dotnet new moderato-app`, `templates/app`)
```
package.json  pnpm-workspace.yaml  turbo.json  .npmrc  turbo/generators/config.ts
src/js/apps/web/       index.html vite.config.ts size-budget.json public/config.json
  src/  main.tsx router.ts features.ts home.tsx Layout.tsx i18n.ts api/index.ts locales/{en,nl}.json
  test/ setup.ts (MSW, tests only) app.test.tsx
src/js/features/       one package per feature (generated)
```
- Root scripts: `build lint typecheck test size` (turbo), `gen:feature`, `api:generate`, `api:check`.
- `api:generate` / `api:check`: `moderato-api` on `src/<App>.Host/openapi/<App>.Host.json` (written by `dotnet build`, committed) into `apps/web/src/api/schema.gen.ts`. Run `dotnet build` before the first `pnpm build`.
- Dev: `pnpm --filter @<app>/web dev`; Vite proxies `/api` and `/bff` to `https://localhost:7180`. Production: the host serves `apps/web/dist` (`Host:FrontendPath`).
- Runtime config: `public/config.json` (`apiBaseUrl`, `bffBaseUrl`, `idleTimeoutMinutes`): one build, any environment.

## New feature
```bash
pnpm gen:feature --args customer-notes      # creates src/js/features/features-customer-notes
```
Then by hand (the generator prints them):
1. `package.json` of `apps/web`: `"@<app>/features-customer-notes": "workspace:*"`; `pnpm install`.
2. `apps/web/src/features.ts`: import `customerNotesFeature`, `customerNotesMessages`; add them to `features` and `featureMessages` (at the `// features:` markers).
3. Replace the placeholder `openapi/customer-notes.json` (the generated pages are written against it, so it stays until you rewrite them), or point `generate`/`build` at the host's document (`../../../<App>.Host/openapi/<App>.Host.json`) once the pages use the real operations and delete the placeholder; `pnpm --filter @<app>/features-customer-notes generate` (API types + message types); permission `customer-notes.read` guards the navigation entry.
4. Make the generated tests pass for the real pages, translate `nl`.

## Feature layout (generated; `src/js/packages/generators/src/feature.ts`)
```
features-customer-notes/
  openapi/customer-notes.json      input of the API type generation
  src/
    api/index.ts                   appApi<paths>(), queryScope, list/get query options
    api/schema.gen.ts              generated: never edit
    locales/{en,nl,fr,de}.json     base language en; messages.gen.ts is generated
    i18n.ts  search.ts  routes.ts  index.ts   (namespace · URL state · lazy routes · public surface)
    pages/CustomerNotesListPage.tsx  CustomerNotesDetailPage.tsx
  test/setup.ts  CustomerNotes.test.tsx       (uses testApp)
```
`package.json` scripts: `generate`, `build` (= `moderato-api check` + `moderato-i18n check` + `tsc`), `lint` (= eslint + `moderato-i18n validate`), `typecheck`, `test`.

## Routing
- `rootRoute` (shell) renders the app layout around an `<Outlet />`, with the not-found page. Features hang routes under it; the app mounts them.
```ts
// src/js/features/features-demo/src/routes.ts
export const demoListRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'demo',
  validateSearch: validateDemoSearch,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.query({ ...listDemo(deps), staleTime: 'static' }),
  component: lazyRouteComponent(() => import('./pages/DemoListPage.js'), 'DemoListPage'),
});
```
```ts
// src/js/features/features-demo/src/index.ts
export const demoFeature = defineFeature({
  id: 'demo',
  routes: [demoListRoute, demoDetailRoute],
  navigation: [{ label: 'Demo', to: '/demo', permission: 'demo.read' }],
});
```
```ts
// src/js/apps/playground/src/router.ts
export const routeTree = rootRoute.addChildren(routesOf(features));
export const router = createAppRouter(routeTree, queryClient);
```
- Pages are lazy (`lazyRouteComponent` in the feature's `routes.ts`): one chunk per page, loaded when the user shows intent (hover or focus on a link: `createAppRouter` sets `defaultPreload: 'intent'`) with the route's loader data. The size budget guards both: `index-*.js` is the startup chunk, `{ "files": "dist/assets/*Page-*.js", "maxGzipKb": 5, "each": true }` fails when a page is not split off (no match) or grows (without `each` the limit is for the sum). `pnpm test` in `apps/web` needs the features built (they are imported through `dist`; turbo orders it, `pnpm --filter <web> test` alone does not). `useNavigation(features)` lists entries the user has the permission for; the API enforces regardless.
- Pages read URL state with `useRouteSearch(route)` / `useRouteParams(route)` (typed without a registered router).

## Micro-frontends
- Real micro-frontends → shared singletons through an import map by default, Module Federation only for version negotiation (ADR-0040; skill text follows with #40); until then feature packages, keep switching easy. Keep typing; mind versioning; React only.
