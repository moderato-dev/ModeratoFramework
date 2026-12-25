# Shell (`@moderato-dev/shell`)

Source: `src/web/packages/shell/src`. `startApp({ router, queryClient, layout, i18n })` boots an app:
```ts
// templates/app/src/web/src/main.tsx
const i18n = await createAppI18n();
await startApp({ router, queryClient, layout: Layout, i18n, appVersion: import.meta.env.VITE_APP_VERSION });
```
It watches the colour scheme (other tabs' picks), keeps `<html lang>` on the i18n language (WCAG 3.1.1), loads `/config.json`, configures the API client, reports Core Web Vitals and renders `ShellProvider` (providers in order: shell context, UI contracts, error boundary, query client, toasts, auth, layout) around the router. Tests and Storybook use `ShellProvider` directly.

## Runtime config (`/config.json`)
The build's `public/config.json`; a host with `AddModeratoFrontend()` serves `/config.json` = that file + `environment` from its configuration (`Moderato:Frontend`, `Moderato.Hosting` page) + `tenantPath` when the URL names the tenant (`tenants.UsePath`).
- `tenantPath` (`/t/{tenant}`): on `/t/acme/orders` the shell sets the router's basepath and the base of the API and the BFF to `/t/acme`. Routes, `<Link>` and API calls in features stay `/orders`: never write the tenant. The dev server reads it from `public/config.json`.
- `unitPaths` (`["/w/{workspace}/p/{project}"]`, from `units.UsePath`): the same for the unit behind the tenant, `/t/acme/w/core/p/studio/items` → `/items`.

|Key|Meaning|
|-|-|
|`apiBaseUrl`|Base URL of the API (non-empty); `/` when the host serves API and app on one origin|
|`bffBaseUrl`|Base URL of the BFF; `''` = same origin|
|`telemetryEndpoint`|Optional beacon target for web vitals and client errors|
|`environment`|`{ name, label?, tone?, isBannerShown? }` (ADR-0054): the host's environment (`IHostEnvironment.EnvironmentName`, or `Moderato:Frontend:Environment`). Absent (app hosted apart, static file): the shell takes the name from the API's `Moderato-Environment` header|

## BFF contract (no tokens in JavaScript)
Client: `createBffAuth`; server: `Moderato.AspNetCore.Bff` (`/bff/login`, `/bff/logout`, `/bff/user`).
- `GET /bff/user` with `X-CSRF: 1` → `{ sub, name, email?, tenantId?, tenantSlug?, permissions[], logoutUrl, isTenantMissing?, signedInSecondsAgo, lockAfterSeconds? }`; `401` = no session. `isTenantMissing`: the user belongs to no organisation (yet). Without permissions a page says so instead of the app, with a sign-out button (`messages.shell.noTenant`); `startApp({ noTenantPage })` = the app's own page, such as one to create an organisation, `false` = the app's routes handle it. A platform user has permissions and sees the app.
- Login and logout are full-page navigations: `/bff/login?returnUrl=<local path>`; logout goes to `logoutUrl` from the user response (carries the session id) plus `returnUrl`.
- Every API call carries `X-CSRF: 1`; an API 401 means the session ended: `onProblem` → `session.expire()` → the session-expired dialog (below), not a redirect.
- `AuthProvider` loads the user (no session: navigates to login).
- Screen lock (ADR-0047), off unless the host sets `Moderato:Bff:Session:LockAfter` (shared devices): after that time without activity in any tab the page is covered, in every tab and after a reload. The page, its unsaved input and background requests stay. "Sign in" (`session.unlock()`) opens the login in a new tab; the same user goes on where they were. It hides a screen that was left alone; the API still answers the session.
- Another user or tenant after a sign-in: the pages mount again and the caches are emptied, so nothing of the previous user stays. State an app keeps outside React and TanStack Query is its own to clear.
- Session-expired dialog (ADR-0047, `session.ts`): `createSessionWatch` runs `GET /bff/user` (`auth.loadUser`) when the tab becomes visible and when the browser comes online, and every API 401 expires it too. No session → a non-dismissable dialog over the page (`messages.shell.sessionExpired`): the page and its form state stay. "Sign in" opens `/bff/login?returnUrl=/bff/signed-in` in a new tab; that page (the BFF's `/bff/signed-in`) posts `signed-in` on `BroadcastChannel('moderato-session')` and closes itself; every tab then reloads the user and closes the dialog, and the user saves again. Someone else signed in (other user ID or tenant; every check compares, so also after an ordinary sign-in in another tab): every cached query is reset, so the previous user's data leaves the screen and loads again. Logging out in one tab shows the dialog in the others (`signed-out`). A network error is offline, not signed out. An installed iOS web app (`navigator.standalone`, own cookie jar) re-signs in in the same window (`auth.login()`; unsaved input is lost, #175). No dialog with `signIn: false`. The `signed-in` message is only a hint: the shell checks `/bff/user` and closes the dialog only when a user comes back. `BroadcastChannel` reaches tabs of one origin: the BFF must be on the same origin as the SPA (the template serves both from the host).
- `useAuth()` → `{ user, logout }`; `user.id` (BFF `sub`) is the backend's `ICurrentUser.UserId` (the app user id, ADR-0036): a "my orders" list needs no user filter in the request, the handler filters on the current user; `usePermission('x.read')`, `<Authorized permission="x.read">` hide what the user may not do; the API enforces.
- No sign-in (`--auth none`, ADR-0036): the template passes `startApp({ ..., signIn: false })` (`ShellProvider auth={false}`; `auth` is required, so a sign-in app that forgets the client does not compile): no `/bff` calls, no screen lock, a 401 is a logged problem, not a login; the layout has no user menu. `useAuth()` throws (no user); `usePermission`, `<Authorized>` and `useNavigation` let everything through (`usePermissions()` = `'all'`): the anonymous API decides.

## Hosting the built app
The API host serves `src/web/dist` (`builder.AddModeratoFrontend()`, `Moderato:Frontend:Path`): the files, `/config.json` (above), then `index.html` for every GET outside `/api`, `/assets`, `/bff`, `/health`, `/openapi`, `/scalar` that matched no endpoint (ADR-0028), so app routes never start with those. In development Vite proxies `/api` and `/bff` to the host. A separate API host (`api.<app>`): `azure-bicep` `references/hosting.md`. Its `index.html` gets `SecurityHeaders:HtmlContentSecurityPolicy` (same-origin scripts, styles, images, fonts, API calls), the API keeps the strict policy; an inline script in `index.html` would be blocked, keep scripts in modules.

## Building blocks
|Need|Use|
|-|-|
|Routes, navigation|`rootRoute`, `lazyPage`, `loadFile`, `defineFeature`, `routesOf`, `useNavigation`, `createAppRouter`|
|Typed route state|`useRouteSearch(route)`, `useRouteParams(route)`|
|List page state in the URL (ADR-0056)|Route: `const s = listSearch(['Name', 'Capacity'], { sort: 'Name', filters: { status: z.enum([...]) } })` (sort columns = the API's sort enum = `id` of the column; Zod mini, `z.catch` defaults, other params kept; `listSearch()` without sort), `validateSearch: s`, `search: { middlewares: [stripSearchParams(listDefaults(s))] }`. Page: `const list = useListSearch(route)` → `list.query` (query function), `<Table {...list.table} …/>` (sort → page 1; "clear filters" while a filter is active), `const pages = list.pagination(data)` (`null` for one page) → `{pages ? <Pagination {...pages} /> : null}`, `isLoading={list.isLoading(data)}` (also true on the way from a page beyond the last one to the last page), fields in the table's `filters` prop: `list.setFilters({ q })` + `value={list.filters.q}` (page 1, debounced 300 ms, replaces history; page and sort push). `ListQuery` types a query function|
|Details beside a list, in the URL|`const hall = useSidePanel('hall')` (`?hall=<id>`: a link opens it, Back closes it, no filter of the list) → `<SidePanel {...hall.panel} title={…} main={<Table onRowAction={hall.open} …/>}>`; content: `{hall.id ? <HallDetails hallId={hall.id} /> : null}`. A route with its own strict search schema lists the param|
|API client|`appFetch` (the generated client's mutator), `configureApi`, `createShellQueryClient` (retries only network/5xx, twice; a query without data throws to the page's error boundary)|
|Errors|`ErrorBoundary` (global; routes get `ProblemView` through the router), `ProblemView`, `describeError`: a business error shows the catalogue text for `messageKey` + `parameters` (any namespace of the app's i18n that has the key), else `detail`, else `title` (ADR-0045); a 429 without such a text says when to try again (`Retry-After`; `ApiProblem.isRateLimited`, `retryAfterSeconds(error.response)` of `@moderato-dev/i18n`), also when it stops the user from loading|
|Colour scheme (light, dark, system)|`<ColorSchemeSelect />` (label "Colour scheme") in the layout; `useColorScheme()`; remembered per browser. Before the first paint `public/color-scheme.js` (loaded in `index.html` `<head>`; a file, not inline, because of the CSP) sets `data-color-scheme`; `startApp` re-applies it and follows other tabs (`watchColorScheme`)|
|Unsaved changes|`<UnsavedChangesGuard form={form} />` in every edit form (TanStack form state; `when={boolean}` for other state): dialog for in-app navigation, browser prompt on close|
|Units of the path|`<UnitBreadcrumb kinds={{ workspace: t('workspace'), project: t('project') }} />` in `Layout.tsx`, last in the `navigation` of `AppFrame` (a phone gives it its own line): tenant > unit > unit; a level opens a searchable list of the units the user may see, choosing one opens the same page there, else its start page. Which levels have a list: `ListWith` in the host. Own levels: `Breadcrumb` ([page](components/Breadcrumb.md))|
|Forms|`schemaValidation` (Zod mini schema), `fieldConstraints`, `bindField`, `canSave`, `FormErrorSummary`, `FormProblem` (see forms-and-errors)|
|Admin area (one place that lists the admin's screens)|`adminArea([...])` ([admin-area.md](admin-area.md))|
|Notifications bell|`<NotificationBell />` in the app bar (`path` when not `/api/notifications`): unread count, polled at the interval the server sends (set by the client app), inbox in a popover: mark read (with this browser's device), mark all read, archive, more. `NotificationInbox` for a full page; hooks `useInboxState`, `useInbox`. A mail or a push opens `/notifications/<id>` (`notificationDetailPath(id)`): list `notificationsFeature()` in the app's features (`NotificationDetail`, `useNotification`: marks it read on this device). Push (PWA): `<PushToggle />` (or `usePushSubscription`) on a settings page asks the permission, subscribes with the server's VAPID key (`GET /api/notifications/push/key`) and saves the device (`PUT …/push/devices`); it renders nothing where the browser cannot receive push. The service worker is the template's `public/sw.js` (`worker` prop when served elsewhere): shows the push, a tap opens `url` of the payload (same origin only) in an open window or a new one; no offline cache. Backend: [Notifications.Inbox](../../../../moderato-dotnet/skills/packages/references/Moderato.Notifications.Inbox.md)|
|Settings of a tenant or platform admin|`tenantSettings([...])`, `platformSettings([...])`, `useSettingField`, `useSettingChoice`, `SecretSettingField` ([settings-screens.md](settings-screens.md))|
|Cards of other modules on an account page|`<AccountSections sections={…} />`, type `AccountSection` (`id`, `component`); the identity module has the page: `accountPage([...])`|
|Files (ADR-0059)|`<FileUploadField path={…} {...bindField<string \| null>(field)} />` uploads, waits for the virus check and gives the file ID to the form; `FileUploadsField` for more. `apiUrl(path)`: the full address of an API path, for a download link or an image. Example: `dotnet-backend` `files.md`, step 5|
|New version (ADR-0046)|`startApp({ appVersion: import.meta.env.VITE_APP_VERSION })` (the template does): each API response's `Moderato-App-Version` header is compared with it; on any mismatch (a rollback to an older version too) `ShellProvider` shows a non-blocking banner (`messages.shell.newVersion`) with a refresh. A local build (no `VITE_APP_VERSION`) never compares. Coming back to the tab checks with one request (`GET <apiBaseUrl>/health/live`, no cookies: never keeps a session alive); `startApp({ versionCheckIntervalMinutes: 15 })` also checks at an interval while the tab is visible (default off). A call that another version answered with an error: `FormProblem`, `ProblemView` and the not-found page (404) show `messages.shell.outOfDate` ("copy your work and refresh") instead of the error, not for a 401 or a network failure. A page whose file is gone (`lazyPage`): "new version" with a refresh, or the network error when the server does not answer. Nothing refreshes by itself. Refresh = `refreshApp` (default `reloadPage`); unsaved changes still meet the guard's browser prompt. A PWA passes `refreshApp`: post `SKIP_WAITING` to `registration.waiting`, reload on `controllerchange` (the template has no service worker)|
|Environment banner (ADR-0054)|`ShellProvider` shows a polite status `Alert` above every page (title = label, `messages.shell.environment`) and prefixes the document title (`[ACC] Ticketing`). Rule: every environment but `Production`; labels `Development` DEV, `Test`/`Testing` TEST, `Acceptance` ACC, `Staging` STG, else the name; tone `info` for Development, else `warning`. The app: `startApp({ environmentBanner: { hiddenIn, labels, tones } })`, `false` = off. The host's `label`, `tone`, `isBannerShown` win (one deployment). `environmentBannerOf` is the rule|
|Telemetry|`traceparent` on every API call (one trace browser → backend), `reportWebVitals`, `problemLogger` (4xx from our own frontend are logged)|
|Texts of the shell|Its own i18n namespace `shell` (en, nl; `src/locales`), added to the app's i18n by `ShellProvider`; follows `changeLanguage`; English in another language. The app lists no shell keys. `messages: { shell, ui }` overrides one text|
|Browser support (ADR-0052)|`src/web/.browserslistrc` = the one list (template: `baseline widely available`; a `browserslist` key in `package.json` works too, both at once is an error). `vite.config.ts`: `moderatoBrowserSupport()` + `build.target: browserslistToEsbuild()` (`@moderato-dev/shell/vite`). Another browser → `/unsupported.html` (the supported browsers, every app language); `<script nomodule>` catches browsers without modern JavaScript. Generated files, not inline scripts (CSP)|
|No JavaScript|`moderatoI18n` writes `<noscript>`: "turn on JavaScript", one line per `languages.json` language|

## Test ids
Fixed, so a test of an app needs no translated text (lint `moderato/test-id-query`):

|Shown by|Test ids|
|-|-|
|`Pagination` props of `useListSearch`|`pagination`, `pagination-previous`, `-next`, `-page-<n>`, `-page-size` (own `testId` after the spread: the same suffixes)|
|`Table` with `filters` and a `testId`|`<testId>-clear-filters`|
|Page not found · `ProblemView`|`page-not-found`, `page-not-found-home` · `problem`, `problem-retry`, `problem-refresh`|
|`FormProblem` of an out-of-date page|its `testId` (default `problem`) + `-refresh`|
|`UnsavedChangesGuard`|`unsaved-changes`, `unsaved-changes-stay`, `unsaved-changes-leave`|
|`FileField`, `FileUploadField` · `FileList` with a `testId`|the file input itself (`setInputFiles`), per file `<testId>-file` (attribute `data-state`: `uploading`, `checking`, `ready`, `failed`), `-retry`, `-remove` · `-file`, `-download`, `-remove`|
|Session expired · screen lock · new version|`session-expired`, `session-expired-sign-in` · `screen-lock`, `screen-lock-sign-in`, `screen-lock-sign-out` · `new-version`, `new-version-refresh`|
|Colour scheme · environment · user without a tenant|`color-scheme` · `environment-banner` · `no-tenant`, `no-tenant-sign-out`|
|Settings places|`settings`, `settings-<section id>`, `settings-back`, `settings-refused`; `SecretSettingField`: `<testId>-remove`|
|`NotificationBell` (`notification-bell`)|`notification-unread-count`, `notification-inbox`, `inbox-item-<id>`, `inbox-read-<id>`, `inbox-archive-<id>`, `inbox-read-all`, `inbox-toggle-archive`, `inbox-more`, `inbox-empty`; `NotificationDetail`: `notification-detail`, `notification-detail-title`, `notification-detail-body`|
|`UnitBreadcrumb` (default `testId` `units`)|`units-tenant`, `units-<unit type>`, then `-search`, `-option-<unit id>`; `units-more`|
|The app's layout (template)|`navigation`, `nav-<path>` (`nav-booking-orders`), `user-name`, `sign-out`|

## Testing a feature: `testApp()`
```ts
// src/web/packages/generators/src/feature.ts (generated test)
import { testApp } from '@moderato-dev/shell/testing';
const { element, router } = testApp({ features: [ordersFeature], fetch: backend, path: '/orders', i18n, user: { permissions: ['orders.read'] } });
render(element);
```
Real router, query client and providers; fake `fetch` (or MSW's), fake signed-in user, no retries, `baseUrl` `http://localhost`: the fake sees the OpenAPI path (`/api/orders`).
