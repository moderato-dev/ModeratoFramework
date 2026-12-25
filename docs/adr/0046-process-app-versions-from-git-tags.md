# ADR-0046: App versions from git tags (MinVer, CalVer), version header, new version banner

Accepted · process · 2026-12-17

Owner decision 2026-12-17 (#81, factory phase); replaces the owner's 2026-12-16 draft (pipeline `-p:Version=`, no MinVer). Framework packages keep ADR-0038.

Amendment (#431, owner 2026-12-23): coming back to the tab checks the version with one request, a fixed interval is opt-in; a missing page or a failed call with another version tells the user to refresh. Still no forced reload

Amendment (#79, 2026-12-23): a patch never breaks; Renovate covers the app's `hotfix/*` branches

## Context
- An app needs one version that the build, telemetry, the health endpoint and the browser agree on, without a version file to keep in sync.
- A fix must be possible on exactly what is live while `main` moves on.
- A SPA tab outlives a deployment: it keeps calling a newer API with an older bundle until the user reloads.
- The app template builds with GitHub Actions (`.github/workflows/ci.yml`, #404; the Azure Pipelines file is gone, other CI systems come later, only when provable) and has no deploy stage yet; its Bicep base for App Service is in `infra/`; it ships no service worker.

## Decision
- **Version = git tag.** Tags `vYYYY.N.P` (CalVer: year, release number in that year, patch = hotfix). MinVer computes the version from the nearest tag: `GlobalPackageReference` `MinVer` in the app's `Directory.Packages.props`, `MinVerTagPrefix` `v` in `Directory.Build.props`. An untagged commit gets MinVer's height pre-release (`2026.3.1-alpha.0.4`); a clone without tags `0.0.0-alpha.0.N`. No version file, no `-p:Version=`.
- **CI fetches tags.** Every checkout that builds uses full history (`fetchDepth: 0`, `fetchTags: true`; GitHub Actions `fetch-depth: 0`), or MinVer sees no tag.
- **Release = tag a commit of the integration branch** (`develop`, git-workflow skill: `git tag v2026.3.0 && git push origin v2026.3.0`); the pipeline builds and deploys that tag.
- **Hotfix from the live tag.** The hotfix branch `hotfix/YYYY.N` is branched from the live tag (`v2026.3.0`) when a fix is needed; the fix arrives by PR (`bugfix/<ticket>-…`), the next tag on it (`v2026.3.1`) deploys; the fix is cascaded to `develop` (git-workflow skill).
- **A patch never breaks** (owner, #79): `vYYYY.N.P` with P > 0 carries only fixes and patch updates. No change to an API, integration event, permission or setting that a client or another service must follow, and no migration the running version cannot work with (ADR-0005). Anything else waits for the next release `vYYYY.N+1.0`.
- **Runtime exposure** (`Moderato.ServiceDefaults`, `ServiceVersion`): the entry assembly's informational version without `+metadata` becomes OpenTelemetry `service.version` and the header **`Moderato-App-Version`** on every response, `/health/*` included (the health body stays `Healthy`/`Degraded`/`Unhealthy`). CORS exposes the header.
- **Frontend build version:** `VITE_APP_VERSION`, set by the pipeline to the same MinVer version when it builds the SPA; a local build has none and never compares.
- **New version banner** (`@moderato-dev/shell`): `startApp({ appVersion })` reads the header of every API response; when it differs from the build version the shell shows "A new version is available" with a refresh action. It does not interrupt: the user can save first; a refresh with unsaved changes still meets `UnsavedChangesGuard` (the browser's leave prompt).
- **Version check** (#431): coming back to the tab sends one `GET <apiBaseUrl>/health/live` without cookies (it never keeps a session alive); `startApp({ versionCheckIntervalMinutes })` adds a fixed interval while the tab is visible, off unless set. No check in a local build or once a new version is known.
- **Failed call** (#431): when the failing response itself carries another version, `FormProblem`, `ProblemView` and the not-found page (404) show "This page is out of date: copy your work and refresh" instead of the error. Not for a 401 (the session-expired dialog) or a network failure (no version known).
- **Missing page** (#431): pages load with `lazyPage` (shell). Its file cannot be loaded → the version check runs: the server answers → "A new version is available" with a refresh; no answer → the network error with a retry. Lint `no-restricted-imports` refuses TanStack's `lazyRouteComponent` in features and apps: it reloads the tab by itself.
- **PWA hook:** `startApp({ refreshApp })` replaces the default reload; an app with a service worker posts `SKIP_WAITING` to the waiting worker and reloads on `controllerchange` after the user confirmed. The template has no service worker, so it keeps the default.

## Rejected
|Alternative|Why|
|-|-|
|Version passed by the pipeline (`-p:Version=` from tag or branch name)|Every pipeline and local script must derive it the same way; MinVer does it in the build, from the same tag, everywhere|
|Version file (`version.json`, Nerdbank.GitVersioning)|A file to bump per release; merge conflicts on release branches|
|SemVer for apps|An app has no API consumers that read compatibility from the number; a date says how old a deployment is|
|Version in the health body (JSON)|Changes the probe contract (body is the status only); the header already carries it on every response|
|Polling a version endpoint by default|Extra requests; the header comes free with the calls the app makes anyway. An app can opt in|
|The version check on `/bff/user`|Uses the session cookie, so it could extend the session; an app without sign-in has no BFF|
|Forced reload on mismatch|Loses unsaved input; the user decides when|

## Consequences
- App template: MinVer, tag prefix, full-history checkout; `main.tsx` passes `appVersion: import.meta.env.VITE_APP_VERSION`; shell texts `newVersion.*` translated per `languages.json`.
- A deploy stage (none yet) must set `VITE_APP_VERSION` from MinVer before the SPA build.
- Not decided here (owner, 2026-12-17, #170/#171): recording what is live per environment/ring (GitHub Deployments or Azure DevOps Environments) and an in-app "what's new" / manual for minor and major releases.
- Container builds pass `-p:MinVerVersionOverride=<version>` (no git history in the image); the deploy stage takes `VITE_APP_VERSION` from `dotnet build -getProperty:MinVerVersion`. CI keeps MinVer's MINVER1001 warning visible.
- Every API response is a few bytes larger and states the version publicly; it holds no secret (the release is a public tag in the repository).
