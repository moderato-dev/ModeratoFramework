# Moderato.Modules.AuthorizationServer

Status: connect with consent, refresh, revoke, metadata, tenant per connection, maximum lifetimes, applications with permission groups, self-registering AI products (MCP clients), management API for connections (`IApplicationConnections`), [screens](Moderato.Modules.AuthorizationServer.Screens.md) for admins and users, message about a new connection.

The app as its own OAuth 2.1 authorization server (ADR-0066), on OpenIddict: other programs (API and MCP clients) get access as a user of the app. Opt-in (ADR-0063). The tables come from [`.Migrations`](Moderato.Modules.AuthorizationServer.Migrations.md), certificates from Key Vault with [`.KeyVault`](Moderato.Modules.AuthorizationServer.KeyVault.md). Terms: `docs/GLOSSARY.md`.

## Install
1. `<PackageReference Include="Moderato.Modules.AuthorizationServer" />` in the host; `Moderato.Modules.AuthorizationServer.Migrations` in the Migrator.
2. In the host, next to `AddModeratoBff()` and `AddModeratoIdentity()` (without them the host does not start): the line below. Its endpoints come with the modules of the app. [Screens](Moderato.Modules.AuthorizationServer.Screens.md): optional.
3. In `src/web/app/account/main.tsx`: `startAccount({ …, steps: connectSteps })` from `@moderato-dev/account/connect` ([sign-in pages](../../../../moderato-react/skills/react-frontend/references/sign-in-pages.md)). Without it the user stops at the consent step.

## Use
```csharp
builder.AddAuthorizationServerModule(server => server
    .UseSqlServerConnectionString("AuthorizationServer", fallbackName: "Default")
    .UseKeyVaultCertificates(vault, new ManagedIdentityCredential(...), "oauth-signing", "oauth-encryption",
        newVersionMakesTokensAfter: TimeSpan.FromDays(30))
    .AddPermissionGroup("read", PermissionEffect.Reads, CatalogPermissions.Read, ReservationsPermissions.Read)   // PermissionEffect: using Moderato.AspNetCore.Endpoints;
    .AddPermissionGroup("propose", PermissionEffect.Changes, ReservationsPermissions.OrdersPropose)
    .UseMcpClients(mcp =>   // which AI products may connect: required, no default
    {
        mcp.Policy = McpClientPolicy.VerifiedOnly;
        mcp.VerifiedClients = [KnownMcpClients.ClaudeCode, KnownMcpClients.Claude, KnownMcpClients.Codex];
    })
    .UseConsentMemory(ConsentMemory.AlwaysAsk)   // or RememberUntilChanged: required, no default
    .UseNewConnectionNotice(NewConnectionNotice.None));   // or Notification: tells the user; required, no default
```
```json
"Moderato": { "AuthorizationServer": {
  "RememberTokenCheckFor": "00:00:30",
  "MaximumLifetimes": { "AccessToken": "01:00:00", "RefreshToken": "30.00:00:00", "UnusedRefreshToken": "7.00:00:00" },
  "PlatformMaximumLifetimes": { "RefreshToken": "14.00:00:00" },
  "TenantMaximumLifetimes": { "<tenant id>": { "RefreshToken": "1.00:00:00" } } } }
```

## Applications
```csharp
await applications.RegisterAsync(new ApplicationRegistration("reporting", ApplicationKind.ApiClient)   // IApplications
{
    DisplayName = "Reporting", RedirectUris = [new Uri("https://reports.example.com/callback")],
    PermissionGroups = ["read"], IsTrusted = true,   // your own application: connects without asking the user
}, ct);
```
- `IApplications` is the one place to register, change (`RegisterAsync` again), list and remove (`RemoveAsync`: ends every connection) them. Safe at every start, on several instances. Each is an OAuth client.
- `ApplicationKind`: `WebApplication` · `McpClient` · `ApiClient` → audit channel `web` · `mcp` · `api` (`WorkOriginOptions.ClientChannels` and `WithWorkChannel` go first).
- The audit and `ICurrentOrigin` name the client ID as `application`. The name of the app itself (`WorkOriginOptions.Application`) is only for its own web application: kind `WebApplication`, no redirect addresses; it uses the session and gets no tokens. A user's own secret for a program: [personal keys](Moderato.Modules.AuthorizationServer.PersonalKeys.md).

## AI products (MCP clients)
One client per product, not per user: the product registers itself when a user first connects it. Nobody types a client ID.
|Way|Client ID|Open when|
|-|-|-|
|Metadata document (CIMD): the server reads the document the product publishes|Its `https` address, at most 100 characters|The policy lets that address in|
|Registration (DCR, RFC 7591): `POST /connect/register`|`mcp-<random>`|The platform's policy is `All`|
|`IApplications.RegisterAsync` with `McpClient`|Your choice|Always; a policy of `None` or `NamedProducts` counts for it too|

|`McpClientPolicy`|Lets in|
|-|-|
|`None`|No AI product|
|`NamedProducts`|The verified ones that are also in `NamedClients`|
|`VerifiedOnly`|The allow-list `VerifiedClients` and the ones the app registered|
|`All`|Every client, also unknown ones|

- `McpClientSettings` is a layered setting (ADR-0058, `Moderato:AuthorizationServer:McpClients`): app code → configuration → platform → tenant. Change it with `ISettingsWriter.ChangeAsync<McpClientSettings>(layer, …)`; permissions: `AuthorizationServerPermissions`.
- The platform's values and those of the tenant must both let a product in: a tenant only narrows. A looser value of a tenant is stored but has no effect.
- A product that is no longer let in cannot connect or refresh; an access token it already has works until it expires (`MaximumLifetimes:AccessToken`).
- **The name proves nothing.** `ApplicationRegistration.IsVerified` is true only for the allow-list and the app's own registrations, never for a client of `/connect/register`. Everywhere you show `DisplayName` of one that is not: write "not verified" and show the client ID or the host of the redirect address.
- The server reads a document only over `https`, from a public address (checked at connecting), without redirects or proxy, 10 KB and 5 s at most. A host without direct access to the internet can only use the other two ways.
- A document is used again for as long as it says (15 minutes to 1 day); one that cannot be used is read again after a minute, per instance. Redirect addresses match exactly; on `localhost` any port, as RFC 8252 asks.
- Refused: a client ID or redirect address with a host outside ASCII (look-alike letters; punycode is fine), a redirect address with an `iss` parameter, a `client_name` that is not valid text.
- One IP address (IPv6: one /64) can add 20 unknown clients per hour (`SelfRegistration`). Behind a proxy without forwarded headers (`X-Forwarded-For`) everyone shares that one quota.
- A client that registered itself is removed after a day without a connection. The day starts when the cleanup (every 6 hours) first finds none; an ended connection counts until its rows are deleted (Tokens). A remembered consent keeps a product with a metadata document, not one that posted its registration.
- Claude on the web and desktop calls from Anthropic's servers: the app needs a public address.

## Consent
Every application without `IsTrusted` is asked about on the sign-in page, after the sign-in, whatever way that was. The user sees its name, "not verified" when nobody checked it, the host that publishes it and the host the answer goes to, and unticks the groups it may not have.
|`ConsentMemory`|Asked|
|-|-|
|`AlwaysAsk`|At every connect|
|`RememberUntilChanged`|Again only when it asks for another group, a group gets other permissions, or its name, redirect addresses or verified state change; per user, application and tenant|

- A layered setting (`ConsentSettings`, `Moderato:AuthorizationServer:Consent:Memory`), as the one for AI products: a tenant can only be stricter. `prompt=consent` always asks (Claude Code sends it at every connect). Asked again, also with `AlwaysAsk`: the groups start as the user chose them the last time; a group the application did not ask for then starts ticked, marked "New". That last choice gives no access by itself.
- `RememberUntilChanged` trusts the client ID. A program on the user's computer can use that of another (`localhost`) and connects without a question: choose `AlwaysAsk` when that matters.
- An unticked group stays out of the token, also after a refresh, and is remembered as unticked. Refused: `access_denied` to the client. Nothing ticked is no answer.
- **Tenant**: one per connection. A request that names none (`UsePath`, no tenant in the address) goes on in the one tenant the browser is signed in to; else it asks which: those it is signed in to, or another by its slug. From the consent the user can still go to another one. An application with `IsTrusted` takes the tenant of the session. With only `UseHeader` a browser names no tenant: add `UseSessionChoice()` or `UsePath`.
- Texts of a group: `permission-group.<name>` and `permission-group.<name>.description` in the `locales/*.json` of a module or the overlay; without them the name.
- Take access away: `IUserConnections.EndAsync(user, clientId, ct)` ends the connections and forgets the consent. Both are security events (`ConsentGiven`, `ConsentWithdrawn`). For own code: `IApplicationConnections` lists (`ApplicationConnection`: user, application, groups, tenant, when) and ends (one or all, of one application or all) the working connections of a `ConnectionScope`: `OfUser`, `OfTenant`, `Platform`. The caller decides who gets which scope. Ending stops access and refresh token at once (AA-D3) and forgets the consent of that tenant.

## Permission groups
- The app declares them in code; each is an OAuth scope. An application asks for those it may have (`scope=read offline_access`); without one its calls have no permissions. An AI product that registers itself may ask for every group the app has now, also one added after it registered; the user decides ([Consent](#consent)).
- A call has the permissions of its groups that its user has **now**: roles are asked again at each check (`RememberTokenCheckFor`), roles on units too. So never more than the user, also after losing a role.
- A group taken from an application or from the app stops at the next token. A new one needs a new connection.
- One permission in a group = access to one use case or tool. A permission no module declares: the host does not start. The effect (`Reads`, `Changes`, `Destroys`) is optional: AI clients show it with each tool ([Moderato.AspNetCore.Mcp](Moderato.AspNetCore.Mcp.md#annotations)).
- Own code that reads the user's rights past the principal (an own `IUnitAccess`) also asks `Principal.IsWithinPermissionLimit(permission)`.

## Endpoints
|On the endpoint|Takes|
|-|-|
|`.AcceptAccessToken()` ([Moderato.AspNetCore.Endpoints](Moderato.AspNetCore.Endpoints.md), so modules can use it)|The session (with `X-CSRF`) or an access token, same user and permissions|
|`.RequireAccessToken()` (same package)|An access token only|
|nothing|The session only; an access token is refused|

An endpoint that takes tokens needs `RequireAuthorization(<permission>)`: with "signed in" only, an application without any group gets in.

## What it answers
|Path|What|
|-|-|
|`/connect/authorize`|The user's browser: signs in on the app's own sign-in when needed, gives consent, then goes back to the client. Authorization code with PKCE (`S256`) only; `response_mode=form_post` is refused (ASP.NET Core's `AddOpenIdConnect` default: set `ResponseMode = "query"`). Every error goes to the client with its `state`, at a redirect address registered as its own; else (unknown client or address, an AI product the policy keeps out) the user sees `/account/connect-refused` ([sign-in pages](../../../../moderato-react/skills/react-frontend/references/sign-in-pages.md)) with the error code, and the log has the details|
|`/connect/register`|A client registers itself (JSON); 403 unless the policy is `All`|
|`/connect/token` · `/connect/revoke`|Tokens, refresh tokens (scope `offline_access`) · ends a token|
|`/.well-known/oauth-authorization-server` · `/.well-known/openid-configuration`|Server metadata|
|`/.well-known/oauth-protected-resource[/path]`|Protected resource metadata (RFC 9728); a 401 on a `RequireAccessToken()` endpoint names it in `WWW-Authenticate`|

- One server for every tenant path: `/t/acme/connect/authorize` = `/connect/authorize`, same issuer. A browser that is signed in to one tenant goes on there, without signing in again; signed in to several, the user chooses ([Consent](#consent)).
- Production needs HTTPS; behind a proxy the host must see the public address (forwarded headers).

## Tokens
- Reference tokens: the client gets a meaningless text; the content is in the database, encrypted. Each call looks it up and checks that the user is enabled and the tenant active.
- `RememberTokenCheckFor` remembers the user and permissions of an accepted token per instance. It is the longest time a lost role on the tenant goes on. An ended connection or a revoked token stops at the next call on every instance (one lookup by key per call); blocking a user ends the connections, so that too.
- A blocked user: every call and refresh is refused, and the block ends all connections of the user, also after unblocking. An app with an own user store calls `IUserConnections.EndAllAsync(user, ct)` itself. Another password, by the user or an administrator, ends the connections of that user: the application gets 401 and asks again. Layered setting `Connections:IsEndedByPasswordChange`, default `true`; a tenant can only be stricter, the user has no say. Personal keys go on.
- The principal has `sub` (app user id), `name`, the tenant claim, `client_id` and the permissions. Missing permission: 403.
- One connection = one tenant, that of the session. Another tenant answers 404 `tenancy.tenant-unknown`, as for any user who is no member. A call that names no tenant is in the token's, whatever resolvers the app chose. In an app with tenants, a user in no tenant cannot connect.
- A client may name a `resource` (RFC 8707) of this app only, e.g. `https://app.example.com/mcp`.
- Ended tokens are deleted after 14 days, in the background.

## Certificates
|Where|Without a choice|
|-|-|
|Development|OpenIddict's development certificates, in the user's certificate store|
|Testing|Keys that live as long as the host|
|Any other environment|The host does not start|

- `UseCertificates(provider => new AuthorizationServerCertificates(signing, encryption))`: from any store; RSA with private key.
- Read once, at start. Several at the same time: the one that expires last makes new tokens, the others still read theirs.
- Rotate: add the new one on every instance and restart; remove the old one after the longest `RefreshToken` lifetime. A certificate that is not valid yet is not used for new tokens at start: give the new one a start date after the roll-out, then restart, so no instance meets a token it cannot read. Or name it in `OnlyReading` until every instance has it: it then reads tokens and makes none.

## Configure (`Moderato:AuthorizationServer`)
|Setting|Default|Meaning|
|-|-|-|
|`RememberTokenCheckFor`|required|`00:00:00` = ask user and roles at every call|
|`MaximumLifetimes:AccessToken` · `:RefreshToken` · `:UnusedRefreshToken`|required|The app's maximum. `RefreshToken` counts from connecting: refreshing does not extend it. `UnusedRefreshToken` counts from the last refresh|
|`PlatformMaximumLifetimes` · `TenantMaximumLifetimes:<tenant id>`|—|Can only shorten the level above. Read for every new token; a connection that is over a shorter maximum ends at its next refresh|
|`McpClients:Policy` · `:VerifiedClients` · `:NamedClients` · `Consent:Memory` · `Connections:IsEndedByPasswordChange`|required · empty · empty · required · `true`|See AI products, Consent and Tokens; goes over the choice in code|
|`SelfRegistration:PermitLimit` · `:Window` · `:RemoveUnusedAfter`|20 · 1 hour · 1 day|New clients per IP address (IPv6: per /64), per instance · how long one without a connection is kept|

The lifetimes are native options (ADR-0058): any options source can fill them. A client's own lifetime (`descriptor.SetAccessTokenLifetime(…)`) counts when it is shorter.

## Rules
- [Security](../../../../moderato-engineering/skills/security/SKILL.md) · ADR-0066 · ADR-0063 · ADR-0036
- Applications through `IApplications`; authorizations and tokens through OpenIddict's managers, never these tables.
