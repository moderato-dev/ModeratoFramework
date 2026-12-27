# Templates

`project/`: the copyable project folder (`moderato-app` generates the same files, plus the host, the tests and the frontend); replace `<...>`; Moderato packages come from GitHub Packages with the token in `MODERATO_PACKAGES_TOKEN` (ADR-0013).

|File|Purpose|
|-|-|
|`CLAUDE.md`|Project choices; conventions come from plugins|
|`.claude/settings.json`|Marketplace + enabled plugins|
|`global.json`|.NET SDK 11.0.101, `Moderato.Sdk` version (= framework version), Microsoft.Testing.Platform runner|
|`Directory.Build.props`|Applies `Moderato.Sdk`|
|`Directory.Packages.props`|Versions of non-Moderato packages|
|`.editorconfig`|IDE formatting only|
|`.github/pull_request_template.md`|PR template with DoD|
|`docs/adr/README.md`|Project ADR index|
|`nuget.config`, `.npmrc`|Moderato packages only from the Moderato feed (ADR-0013)|

## Generators
A new app in one command: `dnx Moderato.Cli new <App>` (installs the templates below, runs `moderato-app`, writes `.claude/settings.json`, fills the `CLAUDE.md` choices, first build): [Moderato.Cli](../claude/plugins/moderato-dotnet/skills/packages/references/Moderato.Cli.md).

`dotnet new install Moderato.Templates`; built from `templates/{app,module,feature}` (derived from `tests/Banking`), tested by `node scripts/template-smoke.mjs`. Details: [Moderato.Templates](../claude/plugins/moderato-dotnet/skills/packages/references/Moderato.Templates.md).

|Command|Creates|
|-|-|
|`dotnet new moderato-app -n <App> --auth <scheme> --tenant-resolvers <list> --tenant-catalog <where> --user-scope <who>`|`--single-tenant`: an app for one organisation, no tenant code (ADR-0042); its modules `moderato-module --single-tenant`. Otherwise `--tenant-resolvers` (required, ADR-0064: `path`, `subdomain`, `header`, `session`, `claim`; one or more, comma separated): lines in `Setup/Platform.cs`, for `path` also the dev proxy; `--tenant-catalog` (`configuration` \| `database`, the tenant module) and `--user-scope` (`per-tenant` \| `provider`), both required too. `--mcp` (off): AI clients use the app over MCP, with its own authorization server. `--jobs` (`inmemory` default \| `hangfire`) and `--messaging` (`inprocess` default \| `azureservicebus`): the adapter outside Development and Testing (those run in-process), chosen in code in `Setup/Platform.cs`, only its package referenced; `--worker` implies both production adapters. `--tenants` (default `acme,globex`: tenant slugs, comma separated, at most 10; settings and personas), `--languages` (default `en,nl`: language tags, base first; `languages.json`, the one list the host, web app, generators and convention tests read; other languages than en and nl get their locale files from `MODERATO_WRITE_LOCALES=1 dotnet test --project tests/<App>.ConventionTests`), `--auth` (required, ADR-0036): `fake` (the fake OIDC provider only; refuses to start outside Development/Testing until a real authority is set), `oidc` (Entra ID, Entra External ID, Google), `windows` (Negotiate into the BFF cookie, the only sign-in in production; Development and Testing also have the fake provider), `local` (ASP.NET Core Identity accounts in the identity module, the BFF's sign-in form at `/bff/login?scheme=local`, the only sign-in in production; Development and Testing also have the fake provider), `none` (no sign-in: no BFF, no fake provider, a scheme that answers 401/403 (`AddModeratoNoSignIn`); the web app starts with `signIn: false`, use cases get `--allow-anonymous`, convention test `ServingWithoutSignIn`). Solution: web host (serves the built web app; modules at `/api/<module>`; its parts in `Setup/`: platform, sign-in, own modules, Moderato modules), `--worker`: worker host (own `AppModules.cs`: adapters + `AddReferencedModules()`; `Worker:HealthPort` starts an HTTP `/health/live` and `/health/ready` probe), convention tests, devcontainer, compose, files above, and the frontend: pnpm workspace, `src/web/app`, `src/web/features/`|
|`dotnet new moderato-module -n <M> --app <App>`|All module projects and tests, in `src/<M>/`|
|`dotnet new moderato-feature -n <UseCase> --module <M> --aggregate <A> --kind command\|query`|Contract, errors (`Domain.Shared/<Area>/Errors/`), handler (`Application/<Area>/`), endpoint (`Api/<Area>/`), tests that fail until it is implemented; `--allow-anonymous` (always with an `--auth none` app): `AllowAnonymous()` instead of a permission|
|`pnpm gen:feature --args <name> <Module>` (`turbo gen moderato-feature`)|Frontend feature package in `src/web/features` (`@moderato-dev/generators`)|

- Local dependencies: devcontainer (one container, no Docker inside, SQL Server on demand via `scripts/dev/start-sql.sh`) in every project; `compose.yaml` on a Docker host. No Aspire (ADR-0017).
- Skills: `new-module`, `new-feature` (`moderato-dotnet`) drive these commands and the manual wiring.

## Frontend of the app template
- Until the first release, or to try unreleased changes: pack `@moderato-dev/*` with `node scripts/pack-local-js.mjs` (tarballs in `.npm-local/`, like `.nuget-local/`) and generate with `dotnet new moderato-app -n <App> --auth fake --tenant-resolvers path --tenant-catalog configuration --user-scope provider --local-feed <.nuget-local> --local-js <.npm-local>`. The app's `package.json` then carries `pnpm.overrides` (`file:` tarballs, absolute POSIX path: works on Windows and Linux) and `.npmrc` has no registry; without `--local-js` `.npmrc` points `@moderato-dev` at GitHub Packages (ADR-0013).
- First run: `dotnet build` (writes the OpenAPI documents), `pnpm install`, `pnpm api:generate`, `pnpm build`. Dev: `pnpm --filter @<app>/web dev` with the host on `https://localhost:7180`.
- The host serves `src/web/app/dist`: [Moderato.Templates](../claude/plugins/moderato-dotnet/skills/packages/references/Moderato.Templates.md).
