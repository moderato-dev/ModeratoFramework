# ADR-0028: Frontend in the app template: local tarballs, host-served build

Accepted · frontend · 2026-12-11

Amendment decided 2026-12-16: API under `/api/<module>` (#34); the host mounts modules with a prefix (ADR-0044)

## Context
- `dotnet new moderato-app` must give a working full-stack app. `@moderato/*` are not published yet, as `Moderato.*` is not either (ADR-0013); the .NET side has `--local-feed`.
- One origin (the host) is needed for the BFF cookie (ADR-0026); the SPA needs a fallback to `index.html` that never hides API or host errors.

## Decision
- `node scripts/pack-local-js.mjs` runs `pnpm pack` for every `@moderato/*` package into `.npm-local/` (the counterpart of `.nuget-local/`). `dotnet new moderato-app --local-js <folder>` writes `pnpm.overrides` with `file:` tarballs (absolute POSIX path) into the app's root `package.json` and leaves the registry out of `.npmrc`; without the option `.npmrc` has the Azure Artifacts placeholder. Overrides, not `link:`: the app consumes exactly what a published package would contain (`files`, `exports`, rewritten `workspace:*` ranges).
- The app is a pnpm workspace (`src/js/apps/*`, `src/js/features/*`) with one app, `apps/web`; features are generated (`pnpm gen:feature --args <name>`, answers fixed in `turbo/generators/config.ts`) and registered in `apps/web/src/features.ts`.
- The API client of the app is generated from the committed host document `src/<App>.Host/openapi/<App>.Host.json` (`pnpm api:generate`; `api:check` is part of `build`).
- The host serves the build (`FrontendHosting`): static files from `Host:FrontendPath`, else `wwwroot`, else `../js/apps/web/dist`; `index.html` only for a GET/HEAD that accepts `text/html`, matched no endpoint and is not under `/bff`, `/health`, `/openapi`, `/scalar`. Modules are mounted under `/api/<module>` (ADR-0044); the rule still needs no prefix list, a JSON 404 and a 405 stay as they are, and Vite's dev proxy derives the API prefixes from the OpenAPI document.

## Rejected
|Alternative|Why|
|-|-|
|`link:` to the framework's `src/js/packages`|Consumes sources and workspace ranges, not the package as published; breaks outside the framework checkout|
|Module endpoints at the root (original decision)|Superseded 2026-12-16: the URL must separate API and frontend; the host mounts modules under `/api` (ADR-0044)|
|`MapFallback`|Answers a wrong method with 404 instead of 405 and needs a prefix list|

## Consequences
- After repacking, `pnpm install --force` in the app picks up the new tarballs; pnpm warns about unmet `@moderato/*` peers (the ranges are replaced by `file:`).
- A SPA route that equals a concrete API endpoint path is answered by the API for a navigation: keep them apart.
