# ModeratoApp

A [Moderato](https://github.com/YOUR-ORG/moderato) modular monolith: .NET host, modules as vertical slices.

## Run
```bash
dotnet build                      # also writes src/ModeratoApp.Host/openapi/ (a document per module, one combined): commit it
eval "$(bash scripts/dev/start-sql.sh)"   # SQL Server: devcontainer or Docker host; again: docker compose up -d
dotnet run --project src/ModeratoApp.Migrator
<!--#if (tenantDb || appUsers) -->
dotnet run --project src/ModeratoApp.Host -- seed   # the tenants and their first admins
<!--#endif -->
dotnet run --project src/ModeratoApp.Host
```
Health: `GET /health/live` and `/health/ready`. Settings: `appsettings.json`; the local connection strings are in the
user secrets `dotnet-ModeratoApp` (shared by all projects, written by `start-sql.sh`): `Default` for every database, jobs included, that has no connection string of its own.
No secret in a committed file, also no development one: the SQL password is generated on your machine (Docker host: `.env`, git-ignored; lost it?
`SQL_PASSWORD=x docker compose down -v`, which deletes the local data, and start again). A secret two processes share: `builder.AddModeratoSharedSecret("<key>")` in both generates it in Development;
any other environment fails to start without it.

Devcontainer: `.devcontainer/Dockerfile` builds `FROM` the Moderato base image at this app's Moderato version; add app tools below it. The image is private: `docker login ghcr.io` with a read-only token (`read:packages`) first.

## Frontend
The frontend is a pnpm workspace (React, Vite, Turborepo): the app `src/web/app`, its end-to-end tests `src/web/e2e` and one package per feature in `src/web/features/`.
```bash
dotnet build                      # writes the OpenAPI documents the client is generated from
pnpm install
pnpm api:generate                 # src/web/api (@moderatoapp/api/<module>); `pnpm api:check` fails on drift
pnpm build                        # then dotnet run serves src/web/app/dist (Moderato:Frontend:Path, else wwwroot)
pnpm --filter @moderatoapp/web dev   # dev server: /bff and the API are proxied to https://localhost:7180
pnpm gen:feature --args <name> <Module>    # new feature package; register it in src/web/app/src/features.ts and add the dependency
```
The host answers every GET outside `/api`, `/assets`, `/bff`, `/health`, `/openapi`, `/scalar` that matched no endpoint with `index.html` (a client-side route); those paths keep their 404.

<!--#if (!singleTenant) -->
## Tenant of a request
Generated with `--tenant-resolvers TENANT_RESOLVERS`: the lines in `AddModeratoMultiTenancy` of `src/ModeratoApp.Host/Setup/Platform.cs`. Change them there; two that disagree in one request are refused (400).
<!--#if (byPath) -->
- Path: `https://localhost:7180/t/<tenant>/...`. Another format (`/org/{tenant}`): `Setup/Platform.cs`, and the proxy in `src/web/app/vite.config.ts` (dev server); the host serves `/config.json` with the tenant path.
<!--#endif -->
<!--#if (bySubdomain) -->
- Subdomain: `https://<tenant>.localhost:7180` (accept the certificate warning once: the development certificate is for `localhost`). Replace `example.com` in `Setup/Platform.cs` by your domain; DNS, certificate and redirect URIs: `Moderato.MultiTenancy.AspNetCore` page, Subdomain.
<!--#endif -->
<!--#if (byHeader) -->
- Header: `tenant-id: <tenant id>`, for API and service calls.
<!--#endif -->
<!--#if (bySession && bff) -->
- Session: the tenant this browser signed in to last; `/bff/login?tenant=<tenant id>` chooses another.
<!--#endif -->
<!--#if (byClaim) -->
- Claim: the one tenant in the `tenant_id` claim of the token or session.
<!--#endif -->

<!--#if (tenantDb) -->
Tenants (`--tenant-catalog database`): in the database (`AddTenantsModule` in `Setup/SignIn.cs`, connection string `Tenants`, else `Default`). `seed` creates those of `src/ModeratoApp.Host/Seeding/DemoData.cs`; until then no tenant exists and nobody signs in to one. The app's own code creates one with `ITenantCreator`.
<!--#if (bff) -->
Platform admin: the persona `platform` has no tenant; it chooses one at `/` and manages them at `/tenants` (`@moderato-dev/module-tenants`). Tenant data stays closed.
<!--#endif -->
<!--#else -->
Tenants (`--tenant-catalog configuration`): `Moderato:MultiTenancy:Tenants`, a fixed list. Tenants while the app runs: the tenant module (`Moderato.Modules.Tenants` page).
<!--#endif -->
<!--#else -->
## One organisation
Generated with `--single-tenant`: no tenants (`ModeratoMultiTenancy` is `false` in `Directory.Build.props`). Generate each module with `dotnet new moderato-module ... --single-tenant`.
Tenants later: `ModeratoMultiTenancy` to `true`, `AddModeratoMultiTenancy(...)` and the tenants, personas and tests of a fresh app generated with tenants; per module `.UseTenantIsolation()`, `ITenantIsolatedDbContext` and a `TenantId` column on its tables.
<!--#endif -->

## Sign-in
<!--#if (signIn) -->
<!--#if (authFake) -->
Generated with `--auth fake` (ADR-0036).
<!--#elseif (authOidc) -->
Generated with `--auth oidc` (ADR-0036).
<!--#elseif (authWindows) -->
Generated with `--auth windows` (ADR-0036).
<!--#else -->
Generated with `--auth local` (ADR-0036).
<!--#endif -->
<!--#if (bearer) -->
The API takes bearer tokens only (`--api-auth bearer`: `builder.AddModeratoBearer()` in `Setup/SignIn.cs`, settings `Authentication:Schemes:Bearer`: authority and audience), for a frontend hosted elsewhere. The cookie BFF instead: `builder.AddModeratoBff()` and the `Moderato.AspNetCore.Bff` package.
<!--#else -->
The API takes the BFF's session cookie (`builder.AddModeratoBff()` in `Setup/SignIn.cs`). Bearer tokens only (a frontend hosted elsewhere): `builder.AddModeratoBearer()` instead, without the `Moderato.AspNetCore.Bff` packages and their lines; settings `Authentication:Schemes:Bearer` (authority and audience).
<!--#endif -->
- BFF (Moderato.AspNetCore.Bff): the frontend navigates to `/bff/login`, reads `/bff/user` and calls the API on this host with the
<!--#if (appUsers) -->
  `__Host-bff` session cookie and `X-CSRF: 1`. Settings in `Moderato:Bff`.
- App users (`--user-scope per-tenant`): who signs in is stored per tenant (`AddIdentityModule` in `Setup/SignIn.cs`, connection string `Identity`, else `Default`) and gets the role `viewer`; roles are given in the app (`/api/moderato/identity`),
  not by the identity provider. Roles: a class each in `src/ModeratoApp.Host/Roles/`, only what the app cannot do without (`AllowOwnRoles` in `Setup/SignIn.cs`: admins make the others); their permissions: there or in `Moderato:Identity:RolePermissions`
  (replace the `example.*` placeholders). `seed` names `admin@<tenant>.example` the first admin of each tenant: run it before the first sign-in.
  Screen: `/users` (`@moderato-dev/module-identity`), for roles with `identity.users.read`: search, filter, block and unblock; one page per user: profile, sign-in methods, roles, sessions and sign-in history; with own roles, `/roles` for roles and their permissions.
<!--#else -->
  `__Host-bff` session cookie and `X-CSRF: 1`. Settings in `Moderato:Bff`; the identity provider's roles map to permissions in
  `Moderato:Bff:RolePermissions` (replace the `example.*` placeholders with your modules' permissions).
<!--#endif -->
- Audit log: `/audit` (`@moderato-dev/module-audit`), for roles with `<module>.audit.read-changes` or `<module>.audit.read-views`; sign-ins: `identity.audit.read-security`.
<!--#if (aiClients) -->
- AI clients (`--mcp`): Claude Code connects with `claude mcp add --transport http moderatoapp https://<host>/mcp` and signs in as a
  user of the app, who gives consent. The app is its own authorization server (connection string `AuthorizationServer`, else `Default`).
  - A module offers tools: `IModuleWithMcp` (Moderato.AspNetCore.Mcp page). Group their permissions with `AddPermissionGroup` in
    `Setup/SignIn.cs`: without a group a call has no permissions. The convention test asks for the budget at the first tool.
  - Which AI products may connect, how long consent and tokens last: `Setup/SignIn.cs` and `Moderato:AuthorizationServer`.
  - Outside Development and Testing the host refuses to start without certificates: `server.UseKeyVaultCertificates(...)`
    (Moderato.Modules.AuthorizationServer.KeyVault page).
<!--#endif -->
- Locally: `dotnet run --project tools/FakeOidc` (the fake OpenID Connect provider on http://localhost:5290, Development and Testing
  only), then `dotnet run --project src/ModeratoApp.Host` and open `https://localhost:7180/bff/login`: pick a persona, no password.
<!--#if (singleTenant) -->
  Personas: `personas.json` (`admin` and `viewer`); a convention test keeps their
  roles equal to the host's configuration, and the fake provider's client and redirects equal to `appsettings.Development.json`.
<!--#else -->
  Personas: `personas.json` (`<tenant>-admin` (`admin`) and `<tenant>-viewer` (`viewer`) per tenant; the tenants come from `--tenants` (slugs, default `acme,globex`); their ids are generated GUIDs, replace them with `Guid.CreateVersion7()` values before the first real tenant); a convention test keeps their tenants
  and roles equal to the host's configuration, and the fake provider's client and redirects equal to `appsettings.Development.json`.
<!--#endif -->
  `appsettings.Testing.json` points the Testing environment (integration, flow and E2E tests) at the same fake provider.
  `tools/FakeOidc` is a dev tool (it references `Moderato.Testing.Integration`), never deployed.
<!--#if (authFake) -->
- Production: the fake provider is the only provider, so `appsettings.json` has no `Moderato:Bff:Authority` and the host refuses to
  start outside Development/Testing. Choose a provider before production: set `Moderato:Bff:Authority` (and `RoleClaimType`) with the
  `oidc` values of the table below.
<!--#endif -->
<!--#if (authWindows) -->
- Windows: `AddModeratoBffWindowsSignIn()` adds the `windows` sign-in scheme (Negotiate: Kerberos/NTLM). `/bff/login?scheme=windows`
  challenges it once and signs the Windows account into the same session cookie (`sub` = its SID); `/bff/schemes` lists it. Group
  permissions: `Moderato:Bff:RolePermissions` keyed by group SID. Production: `appsettings.json` has no
  `Moderato:Bff:Authority`, so Windows is the only sign-in and `/bff/login` challenges it; Development and Testing also have the fake
  provider (E2E signs in through it). Windows hosts only (IIS, HTTP.sys, Kestrel on Windows); Linux (Kerberos keytab)
  needs objectSid over LDAP: #166. IIS needs Anonymous authentication enabled and HTTP.sys `Authentication.AllowAnonymous = true`
  (the login endpoint challenges); register the host's SPN (`HTTP/<host>`).
<!--#endif -->
<!--#if (authLocal) -->
- Local accounts: `AddIdentityModule(...)` (ASP.NET Core Identity accounts on EF Core, connection string `Identity`, else `Default`, schema `identity`;
<!--#if (singleTenant) -->
  the Migrator runs `AddIdentity(hasUsersPerTenant: false)`) and `AddModeratoBffLocalSignIn<IdentityModuleUser>()`.
<!--#else -->
  the Migrator runs `AddIdentity(hasUsersPerTenant: true)`, the same choice as the host's `UseUsersPerTenant()`) and `AddModeratoBffLocalSignIn<IdentityModuleUser>()`.
  The sign-in pages know no tenant of an account yet: create local accounts outside a tenant (an account made in a tenant's request cannot sign in).
<!--#endif -->
  The sign-in pages (`src/web/app/account/`, at `/account`) sign the account into the same session cookie (`sub` = its Identity user id). Production:
  `appsettings.json` has no `Moderato:Bff:Authority`, so local accounts are the only sign-in; Development and Testing also have the
  fake provider. Accounts: create them with `UserManager<IdentityModuleUser>.CreateAsync(user, password)` (your register endpoint, a seed);
  role claims (`ClaimTypes.Role`) map to permissions through `Moderato:Bff:RolePermissions` in `appsettings.json` (the same in every environment). Password reset:
  `GeneratePasswordResetTokenAsync` + `ResetPasswordAsync` behind your endpoints. The password check limits attempts itself: 10 per minute per IP and user name, 100 per minute per IP (`Moderato:Bff:LocalSignInRateLimit`); behind a proxy, forward the client IP (`UseForwardedHeaders`) so the limits are per client.
- Stored passwords: hashed with a pepper, the secret `Moderato:Identity:Passwords:Peppers:v1`; without it the host does not start. Development: generated into the user secrets. Azure: `infra/` makes a Key Vault the host reads (`KeyVaultUri`); set the secret once per environment, before the first start, and keep a copy outside Azure: losing it means that everybody resets their password. You need the role Key Vault Secrets Officer:
  `az keyvault secret set --vault-name <keyVaultName> --name Moderato--Identity--Passwords--Peppers--v1 --value "$(openssl rand -base64 32)"`
- Passwords known from data leaks are accepted until you add `.RefuseBreachedPasswords(...)` to `AddIdentityModule` (a list in the app, Have I Been Pwned or both).
<!--#if (localUsers) -->
- Screen: `/users` (`@moderato-dev/module-identity`), for roles with `identity.users.read`: block and unblock an account, change its name, give it a one-time password, see its roles, sessions and sign-in history.
<!--#endif -->
<!--#if (tenantDb) -->
- First admin: give the Migrator the secret settings `Moderato:Identity:FirstAdmin:Email` and `Moderato:Identity:FirstAdmin:Password` (12 characters or more; locally: environment variables with `__`) and the pepper of the host (locally: start the host once first), and run it: it adds one account with the role `platform` (manages the tenants at `/tenants`), only while there is none (`AddFirstAdmin` in `DatabaseMigrations.cs`). Sign in, choose an own password, then remove the password from the settings.
<!--#else -->
- First admin: give the Migrator the secret settings `Moderato:Identity:FirstAdmin:Email` and `Moderato:Identity:FirstAdmin:Password` (12 characters or more; locally: environment variables with `__`) and the pepper of the host (locally: start the host once first), and run it: it adds one account with the role `admin`, only while there is none (`AddFirstAdmin` in `DatabaseMigrations.cs`). Sign in, choose an own password, then remove the password from the settings.
<!--#endif -->
<!--#endif -->

|OpenID Connect provider|`Moderato:Bff:Authority`|`RoleClaimType`|Notes|
|-|-|-|-|
|Entra ID|`https://login.microsoftonline.com/<tenant-id>/v2.0`|`roles`|App roles of the app registration|
|Entra External ID|`https://<tenant>.ciamlogin.com/<tenant-id>/v2.0`|`roles`|Customers; app roles as for Entra ID|
|Google|`https://accounts.google.com`|-|No role claim: roles come from the app|

Public client (PKCE, no client secret) at the fake provider. A real provider that wants a confidential client: `Moderato:Bff:ClientSecret`
from Key Vault or user secrets, never in a committed file. Register the two redirect URIs of every environment
(`/bff/signin-oidc`, `/bff/signout-callback-oidc`) at the identity provider.
<!--#else -->
Generated with `--auth none` (ADR-0036): no user sign-in. The host registers only a scheme that never signs in (`AddModeratoNoSignIn`; no BFF, no bearer tokens, no
fake provider), so every endpoint of the app's modules allows anonymous access: generate use cases with
`dotnet new moderato-feature ... --allow-anonymous` (`AllowAnonymous()`, no permission); the convention test `ServingWithoutSignIn`
fails on one that requires authorization. Framework module endpoints (audit) keep their permission: anonymous callers get 401 (a signed-in user cannot exist). The web
app starts with `startApp({ ..., signIn: false })`: no `/bff` calls, no screen lock, no user menu; permission checks in the
client let everything through. Adding sign-in later: regenerate with `--auth oidc` and copy `Setup/`, `appsettings*.json`,
`tools/FakeOidc`, `personas.json`, `main.tsx` and `Layout.tsx`; replace `AllowAnonymous()` with `RequireAuthorization(<permission>)`.
<!--#endif -->

## Test
```bash
dotnet test                       # domain and convention tests: nothing needed
dotnet test -p:ModeratoSlowTests=true   # + integration and flow tests (tests/ModeratoApp.FlowTests: flows across modules): MODERATO_TEST_SQL or Docker
node scripts/e2e/run.mjs --affected     # Playwright flows (src/web/e2e) against the running app: MODERATO_TEST_SQL; npx playwright install chromium once
<!--#if (hangfire || serviceBus) -->
node scripts/e2e/run.mjs --check-host   # tools/E2eHost (the host on its production adapters, for --full) starts: MODERATO_TEST_SQL
<!--#endif -->
```
`MODERATO_TEST_SQL` is a server-level connection string; `start-sql.sh` sets it.

## Migrate
`src/ModeratoApp.Migrator` migrates every database before the new version of the host starts, with an identity that may run DDL (the host needs data rights only: `db_datareader` + `db_datawriter`; as `db_owner` it could change the audit). Each module has its own version table. In Development (`dotnet run --project src/ModeratoApp.Migrator`) it creates a database that is missing; elsewhere the database is the infrastructure's. Any runner that starts a process or a container runs it: a pipeline step (`dotnet ModeratoApp.Migrator.dll`) or a container job (e.g. an Azure Container Apps job) before the host's new revision. Schema changes go expand → contract: add first, drop or rename only in a later release than the code that stops using it. `Program.cs` is one line (`ModeratoMigrator.RunAsync`); `DatabaseMigrations.Configure` lists the steps. Schema only: no app services, so no demo data (that is the host's `seed`, below). Connection strings (`ConnectionStrings:<Module>`, else `Default`; authentication inside the connection string; the runner's identity needs DDL rights): the `Moderato.Migrations` package doc.

<!--#if (singleTenant) -->
`dotnet run --project src/ModeratoApp.Host -- seed` (after the Migrator) runs `Seeding/DemoData.cs`: empty, fill it with demo data through the modules' use cases (idempotent).
<!--#else -->
<!--#if (tenantDb || appUsers) -->
`dotnet run --project src/ModeratoApp.Host -- seed` (after the Migrator, before the first sign-in) runs `Seeding/DemoData.cs`: the tenants and their first admins; add demo data through the modules' use cases (idempotent, tenant by tenant).
<!--#else -->
`dotnet run --project src/ModeratoApp.Host -- seed` (after the Migrator) runs `Seeding/DemoData.cs`: empty, fill it with demo data through the modules' use cases (idempotent, tenant by tenant).
<!--#endif -->
<!--#endif -->

## Hosts
The web host's `Program.cs` has one line per part, each a file in `src/ModeratoApp.Host/Setup/`: `Platform.cs`, `SignIn.cs`,
`ModeratoAppModules.cs` (the app's own modules), `ModeratoModules.cs` (last: the audit records the modules before it).
`builder.AddReferencedModules()` in `ModeratoAppModules.cs` adds every module the host references (generated at compile time: `AppModules.g.cs`);
a host that runs a subset: copy the generated lines in place of the call and delete the others (a convention test checks that
every subscription and job still has a host). `src/ModeratoApp.Host` is the web host (settings: `WebHostOptions.cs`); modules are mounted at `/api/<module>` (`Moderato:Modules:<moduleName>:RoutePrefix` overrides one).
Adapters are chosen in code in `Setup/Platform.cs`: Development and Testing run the in-process transport and in-memory jobs; other
environments run the adapters picked at generation (`--messaging azureservicebus`, `--jobs hangfire`; the host references only
those packages). A flow test on the production adapters replaces them in its fixture (`ReplaceModeratoMessagingTransport`,
`ReplaceModeratoJobsAdapter`). Background work (subscriptions, jobs) runs in the web host by default. Heavy jobs: generate with
`--worker` (`src/ModeratoApp.Worker`, its own `AppModules.cs`, no HTTP; implies Azure Service Bus and Hangfire), set
`Host:BackgroundWork=Worker` in the web host, and run the worker as its own process (`dotnet run --project src/ModeratoApp.Worker`; emulator: `docker compose --profile servicebus up -d`).

## Add
```bash
<!--#if (singleTenant) -->
dotnet new moderato-module -n Catalog --app ModeratoApp --single-tenant   # in this folder; the hosts and the Migrator pick it up
<!--#else -->
dotnet new moderato-module -n Catalog --app ModeratoApp        # in this folder; the hosts and the Migrator pick it up
<!--#endif -->
dotnet new moderato-feature -n AddProduct --module Catalog --aggregate Product --kind command
```
Moderato packages come from GitHub Packages (`nuget.config`, `.npmrc`; ADR-0013): set `MODERATO_PACKAGES_TOKEN` (a classic PAT with `read:packages`) locally and as a secret pipeline variable. Export it in your shell profile: without it every `pnpm` call warns `Failed to replace env in config: ${MODERATO_PACKAGES_TOKEN}` (the GitHub Packages `.npmrc` reads it). Generated with a local feed: switch the `moderato` source to GitHub Packages and remove its `globalPackagesFolder` before the first commit.
`renovate.json`: weekly update PRs on `develop` and `hotfix/*` (patch only there). One `moderato` group moves the SDK, `Moderato.*`, `@moderato-dev/*` and the devcontainer tag together; its `automerge` stays `false` until you record the risk analysis. Install the Renovate app on GitHub. The Moderato feeds (GitHub Packages, `ghcr.io`) need the read-only `MODERATO_PACKAGES_TOKEN` as a Mend app repo or org secret (the `hostRules` read it). Not yet covered (follow-up): Moderato plugins in the group, and `upgrade` code fixes in the update PR (needs self-hosted Renovate `postUpgradeTasks`).

`.github/workflows/ci.yml` (GitHub Actions only for now): on pull requests (not drafts), release tags and by hand: build, fast and slow tests, OpenAPI drift, frontend checks, Bicep lint; the Playwright flows (`src/web/e2e`) by hand or with the pull request label `e2e`. Secret `MODERATO_PACKAGES_TOKEN`. Other CI systems follow only when they can be proven, chosen through the start CLI.
`infra/`: Bicep base for Azure App Service (Linux): Log Analytics and Application Insights, plan, web host with a managed identity, Azure SQL with Entra-only sign-in (with local accounts also a Key Vault); one `.bicepparam` per environment (`tst`, `acc`, `prd`). `az deployment group create -g <rg> -f infra/main.bicep -p infra/tst.bicepparam`; PSRule for Azure checks it in `security.yml`. Add Key Vault, Service Bus and the rest next to it.
`.github/workflows/security.yml`: gitleaks, Trivy, PSRule for Azure (Semgrep and ZAP optional via repository variables); triage in `.gitleaksignore`, `.trivyignore`, `ps-rule.yaml`, every entry with reason and expiry. `renovate.json` keeps actions and tools pinned.
