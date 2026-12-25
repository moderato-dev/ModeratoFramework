# Moderato.Modules.AuthorizationServer

Status: connect, refresh, revoke, metadata, one tenant per connection, maximum lifetimes, applications with permission groups, AI products (MCP clients) that register themselves. Not yet: the consent step (#257): until then only an application with `IsTrusted` connects, so a product that registers itself is answered `consent_required`.

The app as its own OAuth 2.1 authorization server (ADR-0066), on OpenIddict: other programs (API and MCP clients) get access as a user of the app. Opt-in (ADR-0063). The tables come from [`.Migrations`](Moderato.Modules.AuthorizationServer.Migrations.md), certificates from Key Vault with [`.KeyVault`](Moderato.Modules.AuthorizationServer.KeyVault.md). Terms: `docs/GLOSSARY.md`.

## Install
1. `<PackageReference Include="Moderato.Modules.AuthorizationServer" />` in the host; `Moderato.Modules.AuthorizationServer.Migrations` in the Migrator.
2. In the host, next to `AddModeratoBff()` and `AddModeratoIdentity()` (without them the host does not start): the line below. Nothing to map.

## Use
```csharp
builder.AddAuthorizationServerModule(server => server
    .UseSqlServerConnectionString("AuthorizationServer", fallbackName: "Default")
    .UseKeyVaultCertificates(vault, new ManagedIdentityCredential(...), "oauth-signing", "oauth-encryption",
        newVersionMakesTokensAfter: TimeSpan.FromDays(30))
    .AddPermissionGroup("read", PermissionEffect.Reads, CatalogPermissions.Read, ReservationsPermissions.Read)
    .AddPermissionGroup("propose", PermissionEffect.Changes, ReservationsPermissions.OrdersPropose)
    .UseMcpClients(mcp =>   // which AI products may connect: required, no default
    {
        mcp.Policy = McpClientPolicy.VerifiedOnly;
        mcp.VerifiedClients = [KnownMcpClients.ClaudeCode, KnownMcpClients.Claude, KnownMcpClients.Codex];
    }));
```
```json
"Moderato": { "AuthorizationServer": {
  "RememberTokenCheckFor": "00:00:30",
  "MaximumLifetimes": { "AccessToken": "01:00:00", "RefreshToken": "30.00:00:00" },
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
- The audit and `ICurrentOrigin` name the client ID as `application`. The name of the app itself (`WorkOriginOptions.Application`) is only for its own web application: kind `WebApplication`, no redirect addresses; it uses the session and gets no tokens.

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
- They may ask for every permission group; the user decides (#257).
- One IP address (IPv6: one /64) can add 20 unknown clients per hour (`SelfRegistration`). Behind a proxy without forwarded headers (`X-Forwarded-For`) everyone shares that one quota.
- A client that registered itself is removed after a day without a connection. The day starts when the cleanup (every 6 hours) first finds none; an ended connection counts until its rows are deleted (Tokens).
- Claude on the web and desktop calls from Anthropic's servers: the app needs a public address.

## Permission groups
- The app declares them in code; each is an OAuth scope. An application asks for those it may have (`scope=read offline_access`); without one its calls have no permissions.
- A call has the permissions of its groups that its user has **now**: roles are asked again at each check (`RememberTokenCheckFor`), roles on units too. So never more than the user, also after losing a role.
- The effect (`Reads`, `Changes`, `Destroys`) is optional: AI clients show it with each tool ([Moderato.AspNetCore.Mcp](Moderato.AspNetCore.Mcp.md#annotations)).
- A group taken from an application stops at its next token. A new one needs a new connection.
- One permission in a group = access to one use case or tool. A permission no module declares: the host does not start.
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
|`/connect/authorize`|The user's browser: signs in on the app's own sign-in when needed, then goes back to the client. Authorization code with PKCE (`S256`) only|
|`/connect/register`|A client registers itself (JSON); 403 unless the policy is `All`|
|`/connect/token` · `/connect/revoke`|Tokens, refresh tokens (scope `offline_access`) · ends a token|
|`/.well-known/oauth-authorization-server` · `/.well-known/openid-configuration`|Server metadata|
|`/.well-known/oauth-protected-resource[/path]`|Protected resource metadata (RFC 9728); a 401 on a `RequireAccessToken()` endpoint names it in `WWW-Authenticate`|

- One server for every tenant path: `/t/acme/connect/authorize` = `/connect/authorize`, same issuer. A browser that is signed in to one tenant goes on there, without signing in again; signed in to several, it goes to the sign-in.
- Production needs HTTPS; behind a proxy the host must see the public address (forwarded headers).

## Tokens
- Reference tokens: the client gets a meaningless text; the content is in the database, encrypted. Each call looks it up and checks that the user is enabled and the tenant active.
- `RememberTokenCheckFor` remembers an accepted check per instance. It is the longest time a blocked user, a lost role on the tenant or a revoked token goes on.
- A blocked user: every call and refresh is refused, and the first one ends all connections of the user. When the app blocks a user, call `IUserConnections.EndAllAsync(user, ct)`: then an old connection also stays closed when nobody used it before the user is unblocked.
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
|`RememberTokenCheckFor`|required|`00:00:00` = check every call|
|`MaximumLifetimes:AccessToken` · `:RefreshToken`|required|The app's maximum. `RefreshToken` counts from connecting; refreshing does not extend it|
|`PlatformMaximumLifetimes` · `TenantMaximumLifetimes:<tenant id>`|—|Can only shorten the level above. Read for every new token; a connection that is over a shorter maximum ends at its next refresh|
|`McpClients:Policy` · `:VerifiedClients` · `:NamedClients`|required · empty · empty|See AI products; goes over the choice in code|
|`SelfRegistration:PermitLimit` · `:Window` · `:RemoveUnusedAfter`|20 · 1 hour · 1 day|New clients per IP address (IPv6: per /64), per instance · how long one without a connection is kept|

The lifetimes are native options (ADR-0058): any options source can fill them. A client's own lifetime (`descriptor.SetAccessTokenLifetime(…)`) counts when it is shorter.

## Rules
- [Security](../../../../moderato-engineering/skills/security/SKILL.md) · ADR-0066 · ADR-0063 · ADR-0036
- Applications through `IApplications`; authorizations and tokens through OpenIddict's managers, never these tables.
