# ADR-0046: App versions from git tags (MinVer, CalVer), deployments per environment, version header

Accepted · process · 2026-12-17

Owner decision 2026-12-17 (#81, factory phase); replaces the owner's 2026-12-16 draft (pipeline `-p:Version=`, no MinVer). Framework packages keep ADR-0038.

## Context
- An app needs one version that the build, telemetry, the health endpoint and the browser agree on, without a version file to keep in sync.
- Which version runs in which environment (or ring) must be visible, and a fix must be possible on exactly what is live while `main` moves on.
- A SPA tab outlives a deployment: it keeps calling a newer API with an older bundle until the user reloads.
- The app template builds with Azure Pipelines and has no deploy stage yet; it ships no service worker.

## Decision
- **Version = git tag.** Tags `vYYYY.N.P` (CalVer: year, release number in that year, patch = hotfix). MinVer computes the version from the nearest tag: `GlobalPackageReference` `MinVer` in the app's `Directory.Packages.props`, `MinVerTagPrefix` `v` in `Directory.Build.props`. An untagged commit gets MinVer's height pre-release (`2026.3.1-alpha.0.4`); a clone without tags `0.0.0-alpha.0.N`. No version file, no `-p:Version=`.
- **CI fetches tags.** Every checkout that builds uses full history (`fetchDepth: 0`, `fetchTags: true`; GitHub Actions `fetch-depth: 0`), or MinVer sees no tag.
- **Release = tag a commit of the integration branch** (`develop`, git-workflow skill: `git tag v2026.3.0 && git push origin v2026.3.0`); the pipeline builds and deploys that tag.
- **Deployments per environment/ring: GitHub Deployments.** Each deploy job records a deployment of the tag for its environment (`test`, `acceptance`, `production`, or a ring such as `production-ring1`); GitHub Actions does this through `environment:`. "What is live where" = the latest successful deployment per environment.
- **Hotfix from the live tag.** The hotfix branch `hotfix/YYYY.N` is branched from the live tag (`v2026.3.0`) when a fix is needed; the fix arrives by PR (`bugfix/<ticket>-…`), the next tag on it (`v2026.3.1`) deploys; the fix is cascaded to `develop` (git-workflow skill).
- **Runtime exposure** (`Moderato.ServiceDefaults`, `ServiceVersion`): the entry assembly's informational version without `+metadata` becomes OpenTelemetry `service.version` and the header **`Moderato-App-Version`** on every response, `/health/*` included (the health body stays `Healthy`/`Degraded`/`Unhealthy`). CORS exposes the header.
- **Frontend build version:** `VITE_APP_VERSION`, set by the pipeline to the same MinVer version when it builds the SPA; a local build has none and never compares.
- **New version banner** (`@moderato-dev/shell`): `startApp({ appVersion })` reads the header of every API response; when it differs from the build version the shell shows "A new version is available" with a refresh action. It does not interrupt: the user can save first; a refresh with unsaved changes still meets `UnsavedChangesGuard` (the browser's leave prompt).
- **PWA hook:** `startApp({ refreshApp })` replaces the default reload; an app with a service worker posts `SKIP_WAITING` to the waiting worker and reloads on `controllerchange` after the user confirmed. The template has no service worker, so it keeps the default.

## Rejected
|Alternative|Why|
|-|-|
|Version passed by the pipeline (`-p:Version=` from tag or branch name)|Every pipeline and local script must derive it the same way; MinVer does it in the build, from the same tag, everywhere|
|Version file (`version.json`, Nerdbank.GitVersioning)|A file to bump per release; merge conflicts on release branches|
|SemVer for apps|An app has no API consumers that read compatibility from the number; a date says how old a deployment is|
|Version in the health body (JSON)|Changes the probe contract (body is the status only); the header already carries it on every response|
|Polling a version endpoint from the SPA|Extra requests; the header comes free with the calls the app makes anyway|
|Forced reload on mismatch|Loses unsaved input; the user decides when|

## Consequences
- App template: MinVer, tag prefix, full-history checkout; `main.tsx` passes `appVersion: import.meta.env.VITE_APP_VERSION`; shell texts `newVersion.*` translated per `languages.json`.
- A deploy stage (none yet) must set `VITE_APP_VERSION` from MinVer before the SPA build and record the GitHub Deployment; an Azure Pipelines app uses a deployment job's `environment:` for the same record.
- Container builds pass `-p:MinVerVersionOverride=<version>` (no git history in the image); the deploy stage takes `VITE_APP_VERSION` from `dotnet build -getProperty:MinVerVersion`. CI keeps MinVer's MINVER1001 warning visible.
- Every API response is a few bytes larger and states the version publicly; it holds no secret (the release is a public tag in the repository).
