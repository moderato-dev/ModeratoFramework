# Ticketing

A [Moderato](https://github.com/YOUR-ORG/moderato) modular monolith: .NET host, modules as vertical slices.

## Run
```bash
dotnet build                      # also writes src/Ticketing.Host/openapi/Ticketing.Host.json: commit it
eval "$(bash scripts/dev/start-sql.sh)"   # devcontainer. Docker host: docker compose up -d
dotnet run --project src/Ticketing.Host -- migrate
dotnet run --project src/Ticketing.Host
```

### Locally with demo data (Docker host): SQL + Keycloak + FakePsp
```bash
docker compose --profile keycloak up -d        # 1433 taken? SQL_PORT=14333 docker compose --profile keycloak up -d
MSYS_NO_PATHCONV=1 docker compose exec sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P Moderato_dev_1 -C -Q "CREATE DATABASE ticketing"
# other port: export ConnectionStrings__Default="Server=localhost,14333;Database=ticketing;User Id=sa;Password=Moderato_dev_1;TrustServerCertificate=True"
#             and the same for ConnectionStrings__Audit and ConnectionStrings__Jobs
dotnet run --project src/Ticketing.Host -- migrate
dotnet run --project src/Ticketing.Host -- seed   # per tenant: Main Hall (3 zones, 60 seats), 2 performances on sale, WELCOME10 + PREMIERE25
dotnet run --project tools/FakePsp                # terminal 2: http://localhost:5280, webhook to http://localhost:5180
dotnet run --project src/Ticketing.Host           # terminal 3: https://localhost:7180
```
Then sign in at `https://localhost:7180/bff/login` as `bob`/`bob` (buyer, `globex-live`): hold seats (`POST /reservations/orders`),
check out, open `redirectUrl` of `GET /payments/orders/{orderId}/payment`, press Pay → the order is Paid. `alice`/`alice` is the
back office of `acme-events` (`QUERY /payments`, refunds, `QUERY /audit/records`). Stop: `docker compose --profile keycloak down`.
Health: `GET /health/live` and `/health/ready`. Settings: `appsettings.json`; connection strings in `appsettings.Development.json`
(`Default` for every database that has none of its own, plus `Audit` and `Jobs`).

## Frontend
`src/js` is a pnpm workspace (React, Vite, Turborepo): `apps/web` and one package per feature in `features/`.
```bash
dotnet build                      # writes the OpenAPI document the client is generated from
pnpm install
pnpm api:generate                 # src/js/apps/web/src/api/schema.gen.ts; `pnpm api:check` fails on drift
pnpm build                        # then dotnet run serves src/js/apps/web/dist (Host:FrontendPath, else wwwroot)
pnpm --filter @ticketing/web dev   # dev server: /bff and the API are proxied to https://localhost:7180
pnpm gen:feature --args <name>    # new feature package; register it in apps/web/src/features.ts and add the dependency
```
The host answers a browser navigation to an unknown path with `index.html`; API calls and `/bff`, `/health`, `/openapi`, `/scalar` keep their 404.

## Sign-in
`Host:Authentication` = `Bff` (default) or `JwtBearer` (`Authentication:Schemes:Bearer`, for a frontend hosted elsewhere).
- BFF (Moderato.AspNetCore.Bff): the frontend navigates to `/bff/login`, reads `/bff/user` and calls the API on this host with the
  `__Host-bff` session cookie and `X-CSRF: 1`. Settings in `Moderato:Bff`; the identity provider's roles map to permissions in
  `Moderato:Bff:RolePermissions` (replace the `example.*` placeholders with your modules' permissions).
- Locally: `docker compose --profile keycloak up -d`, then `dotnet run --project src/Ticketing.Host` and open
  `https://localhost:7180/bff/login` (Keycloak admin: http://localhost:8080, admin/admin).

|Realm `ticketing`|Value|
|-|-|
|Users|`alice`/`alice`: role `admin` (back office), tenant `acme-events` · `bob`/`bob`: role `viewer` (buyer), tenant `globex-live`|
|Client `ticketing-bff`|Confidential, code flow + PKCE (S256); redirect `https://localhost:7180/bff/signin-oidc`, post-logout `…/bff/signout-callback-oidc`|
|Client `ticketing-api`|Public, password grant: bearer tokens for local tools (`JwtBearer`)|
|ID token|`realm_access.roles` and `tenant_id` (user attribute)|

The client secret in `appsettings.Development.json` is the local realm's (dev only). Other environments: `Moderato:Bff:ClientSecret`
from Key Vault or user secrets, never in a committed file. Register the two redirect URIs of every environment at the identity provider.

## Test
```bash
dotnet test                       # domain, convention and flow tests: nothing needed
dotnet test -p:ModeratoSlowTests=true   # + integration tests: MODERATO_TEST_SQL or Docker
```
`MODERATO_TEST_SQL` is a server-level connection string; the devcontainer sets it with `start-sql.sh`.

## Migrate
`dotnet Ticketing.Host.dll migrate` is the deploy pipeline's step before the new version starts. Each module has its own version table.

## Add
```bash
dotnet new moderato-module -n Catalog --app Ticketing        # in this folder; prints the lines to add to the host
dotnet new moderato-feature -n AddProduct --module Catalog --aggregate Product --kind command
```
Switch the `moderato` source in `nuget.config` to your feed before the first commit (ADR-0013).

### The web app
|Feature package|Routes|Needs|
|-|-|-|
|`features-catalog`|`/catalog`, `/catalog/:performanceId`|`catalog.read`|
|`features-booking`|`/booking/performances/:id` (seat picker), `/booking/orders` (mine), `/booking/orders/:id` (price breakdown, discount code, checkout, status)|`reservations.orders.place`|
|`features-backoffice`|`/backoffice/halls`, `/performances`, `/performances/:id` (price list, put on sale, cancel), `/discount-codes`, `/payments` (refund)|`catalog.halls.manage`, `catalog.performances.manage`, `reservations.discounts.manage`, `payments.read` / `payments.refund`|

Demo: start the stack above, `pnpm build`, run FakePsp and the host with `Host__FrontendPath=<repo>/src/js/apps/web/dist`, open https://localhost:7180, sign in as `bob`/`bob` (buyer, `globex-live`), `carol`/`carol` (second buyer) or `alice`/`alice` (back office, `acme-events`). After paying at FakePsp go back to *My orders* (FakePsp has no return URL).

End-to-end flows (real stack running; Chromium, one worker): `pnpm --filter @ticketing/e2e e2e` (first time `npx playwright install chromium` in `src/js/apps/e2e`): book and pay, declined payment frees the seats, two buyers on one seat.
