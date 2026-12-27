# Ticketing

A [Moderato](https://github.com/YOUR-ORG/moderato) modular monolith: .NET host, modules as vertical slices.

## Run
```bash
dotnet build                      # also writes src/Ticketing.Host/openapi/ (a document per module, one combined): commit it
eval "$(bash scripts/dev/start-sql.sh)"   # SQL Server: devcontainer or Docker host; again: docker compose up -d
docker compose up -d mailpit                      # catches the invitation mails: http://localhost:8025
dotnet run --project src/Ticketing.Migrator
dotnet run --project src/Ticketing.Host
```

### Locally with demo data: SQL + FakeOidc + FakePsp
```bash
eval "$(bash scripts/dev/start-sql.sh)"          # 1433 taken? SQL_PORT=14333 in .env first
dotnet run --project src/Ticketing.Migrator
dotnet run --project src/Ticketing.Host -- seed   # per tenant: Main Hall (3 zones, 60 seats), 2 performances on sale, WELCOME10 + PREMIERE25
dotnet run --project tools/FakeOidc               # terminal 2: the identity provider on http://localhost:5290 (personas.json)
dotnet run --project tools/FakePsp                # terminal 3: http://localhost:5280, webhook to http://localhost:5180
dotnet run --project src/Ticketing.Host           # terminal 4: https://localhost:7180
```
Then open `https://localhost:7180/bff/login` and pick `bob` (buyer, `globex-live`): hold seats (`POST /api/reservations/orders`),
check out, open `redirectUrl` of `GET /api/payments/orders/{orderId}/payment`, press Pay → the order is Paid. `alice` is the
back office of `acme-events` (`QUERY /api/payments`, refunds, the audit log at `/audit`). Stop: `docker compose down`.
Health: `GET /health/live` and `/health/ready`. Settings: `appsettings.json`; the local connection strings are in the
user secrets `dotnet-Ticketing` (shared by all projects, written by `start-sql.sh`): `Default` for every database, jobs included, that has no connection string of its own.
No secret in a committed file, also no development one: the SQL password is generated on your machine (Docker host: `.env`, git-ignored; lost it?
`SQL_PASSWORD=x docker compose down -v`, which deletes the local data, and start again). A secret two processes share: `builder.AddModeratoSharedSecret("<key>")` in both generates it in Development;
any other environment fails to start without it.

## Frontend
The frontend is a pnpm workspace (React, Vite, Turborepo): the app `src/web/app`, its end-to-end tests `src/web/e2e` and one package per feature in `src/web/features/`.
```bash
dotnet build                      # writes the OpenAPI documents the client is generated from
pnpm install
pnpm api:generate && pnpm -r run generate   # src/web/api (one client) + message types; `pnpm api:check` fails on drift
pnpm build                        # then dotnet run serves src/web/app/dist (Moderato:Frontend:Path, else wwwroot)
pnpm --filter @ticketing/web dev   # dev server: /bff and the API are proxied to https://localhost:7180
pnpm gen:feature --args <name> <Module>    # new feature package; register it in src/web/app/src/features.ts and add the dependency
```
The host answers every GET outside `/api`, `/assets`, `/bff`, `/health`, `/openapi`, `/scalar` that matched no endpoint with `index.html` (a client-side route); those paths keep their 404.

## Sign-in
The cookie BFF: `builder.AddModeratoBff()` in `Setup/SignIn.cs`; bearer tokens only (a frontend hosted elsewhere): `builder.AddModeratoBearer()` instead, without the `Moderato.AspNetCore.Bff` package.
- BFF (Moderato.AspNetCore.Bff): the frontend navigates to `/bff/login`, reads `/bff/user` and calls the API on this host with the
  `__Host-bff` session cookie and `X-CSRF: 1`. Settings in `Moderato:Bff`; fixed roles and their permissions: a class per role in `src/Ticketing.Host/Roles/`; an admin of an organisation adds own roles at `/roles`.
- App users (`Moderato.Modules.Identity`, ADR-0062): who signs in is stored in schema `identity`, per tenant, and keeps the same app user id
  after a restart (`ICurrentUser.UserId`, the customer of an order). The app manages the roles (`ManageRoles`, `/api/moderato/identity`): who signs in first is `viewer`,
  the address named at the creation of a tenant is its `admin`. Screen: `/users` (`@moderato-dev/module-identity`): search, filter, block and unblock; one page per user; roles: `/roles`. Reservations cancels the unpaid orders of a user without any role left.
- Venues (ADR-0065): the one unit type, `Venue` in Catalog (`Catalog.Application.Contracts/Venues`, table `catalog.Venues`, `AddModeratoUnits` in `Setup/Platform.cs`: `/v/{venue}`); `seed` opens `city-theatre` and `riverside-hall` per organisation. Behind a venue's address, `/v/city-theatre/admin` lists members (`/users`), roles (`/roles`) and the settings of that venue (`/venue`: its name); `venue-admin` (`AppRoles`) is given on one venue and sees only that one.
- Organisations (`Moderato.Modules.Tenants`): in the database; `seed` creates the two of the demo and the platform administrator (`petra`). Screens: `@moderato-dev/module-tenants`.
- AI clients: `claude mcp add --transport http ticketing https://localhost:7180/mcp`; the user signs in and gives consent. Tools: `PerformanceTools`
  (Catalog, read only). The app is its own authorization server; outside Development and Testing it needs certificates (`UseKeyVaultCertificates`).
- Locally: the fake OpenID Connect provider (`tools/FakeOidc`, ADR-0036; no Keycloak): the real code flow + PKCE, no passwords,
  a button per persona of `personas.json` (`{ id, name, tenant, tenantId, email }`; `id` → `sub`, `tenantId` → `tenant_id`).

|Persona|Role, tenant|
|-|-|
|`alice` · `grace`|`admin` (back office), `acme-events` · `globex-live`|
|`bob`, `carol`|`viewer` (buyers), `globex-live`|
|`vera`|`venue-admin` on the venue `city-theatre` of `globex-live` only (the role is given in the admin area; the E2E does it): the admin area of that venue, no other|
|`petra`|`platform`, no tenant: chooses an organisation at `/`, manages its users at `/tenants/<id>`, changes the platform's order settings at `/platform-settings`; its data stays closed|
|`nora`|None: the first admin of the organisation you sign up below. Signed in without it: "You do not belong to an organisation yet"|

### Sign up an organisation
`src/Ticketing.Host/SigningUp/` (request and response in `Catalog.Application.Contracts`): the app's own process, on the blocks of the framework. Tenant, first hall and first admin are one transaction: one part fails, nothing is left behind.
```bash
curl -k https://localhost:7180/api/sign-up -H "X-CSRF: 1" -H "Content-Type: application/json" \
  -d '{"organisationName":"Initech Events","slug":"initech-events","adminEmail":"nora@initech.example","hallName":"Main hall"}'
```
Open the `signInPath` of the answer and pick `nora`: admin of `initech-events`. API only, no page.

### Invite somebody
As `alice`: `/users/invitations`, invite `nora@initech.example` as `admin`. Open the link of the mail in Mailpit in a private window and pick `nora`: she is in `acme-events` with that role at once.
Only a sign-in with the invited, verified address is accepted (`AddInvitations(InvitationAcceptance.OnlyInvitedAddress)`): pick `bob` and the link is refused. A `venue-admin` invites for the own venue only.

Client `ticketing-bff` in `tools/FakeOidc/appsettings.json`: redirect `https://localhost:7180/bff/signin-oidc`, post-logout
`…/bff/signout-callback-oidc`. It refuses any environment but Development/Testing. It issues no bearer tokens for `JwtBearer`.
Public client (PKCE, no client secret) at the fake provider. A real provider that wants a confidential client: `Moderato:Bff:ClientSecret`
from Key Vault or user secrets, never in a committed file. Register the two redirect URIs of every environment at the identity provider.

## Test
```bash
dotnet test                       # domain, convention and flow tests: nothing needed
dotnet test -p:ModeratoSlowTests=true   # + integration tests: MODERATO_TEST_SQL or Docker
```
`MODERATO_TEST_SQL` is a server-level connection string; `start-sql.sh` sets it.

## Migrate
`src/Ticketing.Migrator` (`dotnet Ticketing.Migrator.dll` in a pipeline step or a container job) migrates every database before the new version of the host starts, with an identity that may run DDL. Each module has its own version table.

A local database from before GUID tenant ids (#421): add per tenant `--Moderato:MultiTenancy:Tenants:<n>:Id=<guid> --Moderato:MultiTenancy:Tenants:<n>:Slug=<old id>` with the values of `src/Ticketing.Host/Seeding/DemoData.cs`, or drop it.

Orders in a local database from before the stored app users (#419) belong to the provider's user id, so *My orders* does not show them: drop that database.

A local database from before the tenants were stored (#270): run the Migrator, then `seed`: it creates the two organisations with the same ids and leaves their data.

## Add
```bash
dotnet new moderato-module -n Catalog --app Ticketing        # in this folder; the hosts and the Migrator pick it up
dotnet new moderato-feature -n AddProduct --module Catalog --aggregate Product --kind command
```
Switch the `moderato` source in `nuget.config` to your feed before the first commit (ADR-0013); with a local feed, also remove its `globalPackagesFolder`.

### The web app
|Feature package|Routes|Needs|
|-|-|-|
|`features-catalog`|`/catalog`, `/catalog/:performanceId`|`catalog.read`|
|`features-booking`|`/booking/performances/:id` (seat picker), `/booking/orders` (mine), `/booking/orders/:id` (price breakdown, discount code, checkout, status)|`reservations.orders.place`|
|`features-backoffice`|`/backoffice/halls`, `/performances`, `/performances/:id` (price list, put on sale, cancel), `/discount-codes`, `/payments` (refund)|`catalog.halls.manage`, `catalog.performances.manage`, `reservations.discounts.manage`, `payments.read` / `payments.refund`|

Demo: start the stack above, `pnpm build`, open https://localhost:7180 and pick `bob`, `carol` (buyers, `globex-live`) or `alice`
(back office, `acme-events`). After paying at FakePsp you are back at your order.

### End-to-end tests (Playwright, `src/web/e2e`)
```bash
node scripts/e2e/run.mjs --affected   # E2E-fast, only the areas this change touches (after every ticket); MODERATO_TEST_SQL set
node scripts/e2e/run.mjs              # all: @catalog, @booking, @backoffice · --grep @booking · --full: Service Bus + Hangfire (host via tools/E2eHost)
node scripts/e2e/run.mjs --check-host # only: tools/E2eHost starts (SQL Server, no Service Bus, no browser)
```
Builds, creates `ticketing_e2e_<random>` (migrated + seeded), starts FakeOidc, FakePsp and the host, runs Chromium, drops the
database; logs in `artifacts/e2e/`. Paths → tags: `src/web/e2e/areas.json`. First time: `npx playwright install chromium`
in `src/web/e2e`.
