# Moderato.Templates

`dotnet new` templates derived from the compiled Banking reference: `moderato-app`, `moderato-module`, `moderato-feature`.

A new app: `dnx Moderato.Cli new <App>` does install + `moderato-app` + Claude Code settings + first build ([Moderato.Cli](Moderato.Cli.md)).

## Install
1. `dotnet new install Moderato.Templates` (from the Moderato feed; locally: `dotnet new install .nuget-local/Moderato.Templates.<version>.nupkg`)
2. Generate: app once, then modules and features inside the app root.

## Use
```bash
dotnet new moderato-app -n Ticketing --auth fake --tenant-resolvers path --tenant-catalog database --user-scope per-tenant   # required: --auth fake|oidc|windows|local|none; --tenant-resolvers path,subdomain,header,session,claim (one or more, comma separated), --tenant-catalog and --user-scope (below), or --single-tenant instead of these three; [--tenants acme,globex] [--languages en,nl] [--moderato-version x.y.z] [--local-feed <folder>] [--local-js <folder>]
cd Ticketing
dotnet new moderato-module -n Catalog --app Ticketing               # [--integration Sanctions] [--single-tenant]
dotnet new moderato-feature -n AddProduct --module Catalog --aggregate Product --kind command   # or query (list), get (one by ID), lookup (QUERY); [--area Products]
```

|Template|Creates|You still do (printed, exact lines in the generated files)|
|-|-|-|
|`moderato-app`|`.slnx`, `Ticketing.Host` (web pipeline; `Setup/`: `Platform.cs` with the adapters chosen in code (in-process/in-memory in Development and Testing; `--messaging azureservicebus`, `--jobs hangfire` elsewhere, only those packages referenced), `SignIn.cs`, `TicketingModules.cs` with `AddReferencedModules()`, `ModeratoModules.cs`; `HostSettings`, `seed` hook `Seeding/DemoData.cs` (empty, or the tenants and first admins), OpenAPI at build), `--worker`: `Ticketing.Worker` (generic host, own `AppModules.cs`; Service Bus + Hangfire; web host `Host:BackgroundWork=Worker`), `Ticketing.Migrator` (every database: modules, audit, Hangfire with `--jobs hangfire`; creates a missing database in Development), `ConventionTests` (+ the host loads no migrations, every subscription and job has a host) (+ emulator topology; with sign-in: `personas.json` and the fake OIDC provider vs configuration), `FlowTests` (flows across modules, one placeholder),  the frontend (below), `global.json` (Moderato.Sdk), `nuget.config`, `Directory.*`, `.devcontainer/`, `compose.yaml`, `CLAUDE.md`, `.claude/settings.json`, `README.md`|Replace the feeds in `nuget.config` (and drop its `globalPackagesFolder`) / `.npmrc` when generated with `--local-feed` / `--local-js`; `dotnet build`, `pnpm install`, `pnpm api:generate` before the first `pnpm build`|
|`moderato-module`|In `src/<Module>/`: 8 projects (incl. `Database.Migrations`; + `Infrastructure.<Integration>`), `Domain.Tests`, `IntegrationTests` (+ schema-vs-model test), in the app's convention tests `FollowingThe<Module>Conventions.cs`; adds them to the solution|None: the hosts (`AddReferencedModules()`) and the Migrator (`migrator.AddReferencedModules()`) pick the module up; settings in `src/<Module>/README.md`|
|`moderato-feature`|Contract(s), error union (command) or `NotFound` (get), handler, endpoint, permission, integration test + domain test (command)|Module: handler + `Map<>()`, permission in `All`, translations (comment atop the endpoint)|

- The generated root is self-contained (own `global.json`, `nuget.config` with `<clear />`, `Directory.Build.props`, `Directory.Packages.props`, `pnpm-workspace.yaml`), so it can live inside another repository (the Ticketing sample is in `samples/`): keep those files.
- Local feed or hive for testing templates: `dotnet new install <nupkg> --debug:custom-hive <folder>` (see `scripts/template-smoke.mjs`).
- The frontend of `moderato-app`: pnpm workspace (`package.json`, `pnpm-workspace.yaml`, `turbo.json`, `.npmrc`, `turbo/generators/config.ts`), `src/web/app` (shell, `ui-tailwind`, i18n en/nl, start page, Vite proxy of `/api`, `/bff` and `/config.json` to `https://localhost:7180`, MSW in tests only, size budget) and `src/web/features/` for `pnpm gen:feature --args <name> <Module>` (feature steps: `react-frontend` skill, architecture). The API client `src/web/api` (`@<app>/api/<module>`) is generated from the module documents in `src/<App>.Host/openapi/` (`pnpm api:generate`; `pnpm api:check` fails on drift).
- The host serves the built web app (`builder.AddModeratoFrontend()`, Moderato.Hosting): files from `Moderato:Frontend:Path`, else `wwwroot` (publish copies `dist` there), else `../web/app/dist`; `index.html` for every GET or HEAD that matched no endpoint and is outside `/api`, `/assets`, `/bff`, `/health`, `/openapi`, `/scalar` (ADR-0028). Unknown API paths and missing built files keep their 404; no build present: API only. Tested by `ServingTheFrontend` in the generated convention tests.
- The generated tests fail until the use case is implemented, on purpose: `<Feature>Rules` (command, `Assert.Fail`) and the success case of `<Feature>OverHttp`; the handler throws `NotImplementedException`.
- The hosts (`AddReferencedModules()`) and the convention tests reference module projects by pattern; without modules the audit module is skipped (it refuses to run empty) and `MapModules` maps nothing. Modules are mounted at `/api/<module>` (ADR-0044).
- Third-party versions come from `Moderato.Sdk` (the app's `Directory.Packages.props` lists only its own packages); the SDK also copies package XML docs next to a host's assemblies (OpenAPI examples).

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`--single-tenant` (app and module)|off|One organisation: no tenant code, `ModeratoMultiTenancy` `false`, personas `admin` and `viewer`. An app takes it or the three choices about tenants, and its modules the same (ADR-0042)|
|`--tenant-catalog`|none: choose|`configuration`: `Moderato:MultiTenancy:Tenants`, a fixed list. `database`: the [tenant module](Moderato.Modules.Tenants.md) in host, worker and Migrator, reserved old slugs, `seed` creates `--tenants`; with the cookie BFF also its screens and the persona `platform`|
|`--user-scope`|none: choose|`per-tenant`: the [identity module](Moderato.Modules.Identity.md) with `UseUsersPerTenant()` and `ManageRoles`, one class per code role in `Roles/`, `seed` names `admin@<tenant>.example` the first admins; with the cookie BFF and `--auth` `fake`, `oidc` or `local` (local accounts: without `ManageRoles`). `provider`: no users in the app, roles from the sign-in (`Moderato:Bff:RolePermissions`); the platform admin then manages tenants, not their users|
|`--mcp`|off|AI clients use the app over MCP ([Moderato.AspNetCore.Mcp](Moderato.AspNetCore.Mcp.md)): `/mcp` with the tools of every module, the [authorization server](Moderato.Modules.AuthorizationServer.md) in host and Migrator, the consent step on the sign-in pages, the committed tool list and its budget (0 until the first tool: choose). Needs the app users: `--user-scope per-tenant` with `--auth` `fake` or `oidc` and the cookie BFF; local accounts: #165; `--single-tenant`: [by hand](Moderato.AspNetCore.Mcp.AddByHand.md). Production needs certificates|
|`--moderato-version`|framework version|`Moderato.Sdk` version in `global.json`|
|`--local-feed`|none|Folder of locally packed NuGet packages as the `moderato` source; packages extract into `<folder>-packages` (`globalPackagesFolder`), never the shared global packages folder (same version, new content per pack); no trailing slash|
|`--local-js`|none|Folder of locally packed `@moderato-dev/*` tarballs (`node scripts/pack-local-js.mjs` in the framework repo, `.npm-local/`): `pnpm.overrides` in the app's `package.json` point at the files; the registry line of `.npmrc` is left out. Empty: GitHub Packages registry (ADR-0013). After repacking: `pnpm install --force`|
|`--integration`|none|Adds the outbound HTTP project; needs `Moderato:Http:Clients:<kebab>:BaseAddress`|
|`--kind`, `--area`|`command`, aggregate + `s`|Use case kind: `command` `POST /<area>`, `query` `GET /<area>` (paged list), `get` `GET`+`HEAD /<area>/{id}` (`ETag`), `lookup` `QUERY /<area>`; folder, namespace and the resource route; the contracts use `<Aggregate>Id`, which must exist in `Domain.Shared`|

## Rules
- Gate: `node scripts/template-smoke.mjs` (slow: packs NuGet and JS, installs into an isolated hive, generates, builds with 0 warnings, tests; then `pnpm install`, API client generation and drift check, `pnpm gen:feature`, `pnpm build lint typecheck test size`).
- [architecture.md](../../dotnet-backend/references/architecture.md)
