# ADR-0028: Frontend in the app template: local tarballs, host-served build

Accepted · frontend · 2026-12-11

Amended 2026-12-26 (#528): the whole frontend of an app lies in one folder, `src/web` (`app`, `api`, `features/*`, `shared`, `e2e`); this replaces the five folders next to the modules (owner choice of 2026-12-20)

Amended 2026-12-16 (#34, #73): API under `/api/<module>`, the host mounts modules with a prefix (ADR-0044); the SPA fallback serves everything outside `/api` and the host's paths; separate API host and gateway documented

## Context
- `dotnet new moderato-app` must give a working full-stack app. `@moderato-dev/*` are not published yet, as `Moderato.*` is not either (ADR-0013); the .NET side has `--local-feed`.
- One origin (the host) is needed for the BFF cookie (ADR-0026); the SPA needs a fallback to `index.html` that never hides API or host errors.

## Decision
- `node scripts/pack-local-js.mjs` runs `pnpm pack` for every `@moderato-dev/*` package into `.npm-local/` (the counterpart of `.nuget-local/`). `dotnet new moderato-app --local-js <folder>` writes `pnpm.overrides` with `file:` tarballs (absolute POSIX path) into the app's root `package.json` and leaves the registry out of `.npmrc`; without the option `.npmrc` has the Azure Artifacts placeholder. Overrides, not `link:`: the app consumes exactly what a published package would contain (`files`, `exports`, rewritten `workspace:*` ranges).
- The app is a pnpm workspace (`src/web/*` and `src/web/features/*`: `app`, `api`, `shared`, `e2e`) with one app, `src/web/app`; features are generated (`pnpm gen:feature --args <name> <Module>`, the module being the backend module whose client the feature imports (ADR-0048); other answers fixed in `turbo/generators/config.ts`) and registered in `src/web/app/src/features.ts`.
- The API client of the app is generated from the committed module documents in `src/<App>.Host/openapi/` into `src/web/api` (`pnpm api:generate`; `api:check` is part of its `build`; #284, #85).
- The host serves the build (`FrontendHosting`; since ADR-0054 `AddModeratoFrontend` in Moderato.Hosting, `Moderato:Frontend:Path`): static files from `Host:FrontendPath`, else `wwwroot`, else `../web/app/dist`; `index.html` for every GET/HEAD that matched no endpoint and is outside `/api` (every module is mounted there, ADR-0044), `/assets` (a stale hashed file stays a 404) and the host's paths `/bff`, `/health`, `/openapi`, `/scalar`. No `Accept` sniffing: the fixed prefix list separates API and app. Vite's dev proxy forwards `/api` and `/bff`; `testApp` (`@moderato-dev/shell/testing`) uses base URL `http://localhost`, so fakes see the OpenAPI paths.
- One origin stays the default. A separate API host (`api.<app>`, SPA on static hosting) is an option, not built: it must be same-site (subdomain of the same registrable domain, else the `SameSite=Strict` cookie is not sent), and needs CORS with credentials for the exact SPA origin, `credentials: 'include'` in the API client, a BFF `returnUrl` to the SPA origin and the API origin in `connect-src`. A gateway that keeps one origin (`/api`, `/bff` → host, the rest → static files) needs none of that.
- Microservice split (ADR-0044): each service mounts its module; a gateway (YARP) or the BFF host routes the public `/api/<module>` paths to the service (`/api/catalog/{**rest}` → the catalog service), so the SPA, its generated clients and the cookie keep one origin. The BFF then forwards the user's token (YARP proxy mode of ADR-0026, not built).

## Rejected
|Alternative|Why|
|-|-|
|`link:` to the framework's `src/web/packages`|Consumes sources and workspace ranges, not the package as published; breaks outside the framework checkout|
|Module endpoints at the root (original decision)|Superseded 2026-12-16: the URL must separate API and frontend; the host mounts modules under `/api` (ADR-0044)|
|`index.html` only for requests that accept `text/html` (original rule)|Needed while modules shared the root; with `/api` a fetch to an unknown app path is harmless, and the prefix list is simpler|
|Vite proxy per API prefix from the OpenAPI document|One `/api` prefix covers every module|
|`MapFallback`|Answers a wrong method with 404 instead of 405 and needs a prefix list|

## Consequences
- After repacking, `pnpm install --force` in the app picks up the new tarballs; pnpm warns about unmet `@moderato-dev/*` peers (the ranges are replaced by `file:`).
- App routes never start with `/api`, `/assets`, `/bff`, `/health`, `/openapi`, `/scalar` or `/.well-known`.
- A missing file outside `/assets` (`/favicon.ico`, `/robots.txt`, `/sitemap.xml`) gets `index.html` with 200: put such root files in the web app's `public/` (the build copies them to `wwwroot`).
