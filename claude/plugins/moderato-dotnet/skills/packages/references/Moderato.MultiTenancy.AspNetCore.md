# Moderato.MultiTenancy.AspNetCore

The request's user and tenant: fills `ICurrentUser` from the signed-in principal and resolves the tenant (path, subdomain, header, session, claim or the app's own `ITenantResolver`: the app chooses, ADR-0064) into the scoped tenant context of [Moderato.MultiTenancy](Moderato.MultiTenancy.md), checked against `ITenantCatalog`.

## Install
1. `<PackageReference Include="Moderato.MultiTenancy.AspNetCore" />` (or via `Moderato.Layer.Api`)
2. Web host: `builder.AddModeratoDefaults(cultures)` ([Moderato.Hosting](Moderato.Hosting.md)) adds the current user; multi-tenant apps `builder.AddModeratoMultiTenancy(tenants => ...)` (tenants from `Moderato:MultiTenancy:Tenants` + `AddModeratoTenantResolution(...)`), and `app.UseModerato()` puts the middlewares in place. By hand: `services.AddModeratoCurrentUser()`, `services.AddModeratoTenantResolution(tenants => ...)` and an `ITenantCatalog` (`AddModeratoMultiTenancy(configuration)` or the tenant module's).

## Middleware order
`UseModerato()` adds them in this order; an ejected pipeline keeps it:
```csharp
app.UseExceptionHandler();          // problems for everything below
app.UseModeratoTenantAddress();     // /t/acme -> path base, 404, redirect after a rename; starts routing
app.UseAuthentication();
app.UseModeratoCurrentUser();       // ICurrentUser = user ID claim; ICurrentOrigin = caller
app.UseModeratoTenantResolution();  // tenant context, 400/403/404
app.UseAuthorization();             // policies may read user and tenant
app.UseModeratoIdempotency();       // keys scoped per tenant + user; only authorized requests claim
// endpoints (audit scopes and If-Match are endpoint filters)
```

## Choose the resolvers
One or more, no default: an app with tenants and without a resolver does not start.
```csharp
builder.AddModeratoMultiTenancy(tenants => tenants
    .UsePath("/t/{tenant}")   // the web app
    .UseHeader());            // service calls to the API
```
|Resolver|Request|Tabs in different tenants|Choose it for|
|-|-|-|-|
|`UsePath("/t/{tenant}")`|`/t/acme/orders`, `/t/acme/api/...`: pages, API, MCP, sign-in|Yes|Web without DNS work. The format is free: whole segments, `{tenant}` once (`/org/{tenant}`, `/{tenant}`)|
|`UseSubdomain("app.com", "localhost")`|`acme.app.com`|Yes|An address per tenant ([below](#subdomain))|
|`UseHeader()`|`tenant-id: <guid>`|-|API and service calls; a browser navigation sends no header, so not alone for a web app|
|`UseSessionChoice()` ([Bff](Moderato.AspNetCore.Bff.md))|Nothing: the last tenant signed in to in this browser|No, all share one|Clean URLs, one tenant at a time|
|`UseClaim()`|Nothing: the one tenant in the token or session|No|Bearer tokens for one tenant|
|`UseResolver<T>()`|What the app reads|-|Everything else|

- Path: the app sees `/orders` on path base `/t/acme`; endpoints and routes stay as they are. `LinkGenerator`, `CreatedAtRoute` and `Request.PathBase` keep the tenant; the host puts the format in `/config.json` (`tenantPath`), so the shell's router and calls use it too. Outside a request of the tenant (mail, push, job): `TenantLinks.PathOf(slug, "/orders")`, or by ID through the port `ITenantLinks` (`PathOfAsync`, `UriOfAsync`: the whole address, also with a subdomain). Mail and notification links use it.
- `/{tenant}`: every first segment is a tenant, except `ReservedNames`. `PathOf` adds the tenant unless the path starts with that same tenant.
- An authentication handler whose credential is for one tenant sets `CredentialTenantFeature`: that tenant counts when no resolver names one (access tokens of [AuthorizationServer](Moderato.Modules.AuthorizationServer.md)).
- The URL or header alone grants nothing: the user needs the tenant in the claim `ClaimType` (a token may carry several) or, with the BFF, a session in it.

## Subdomain
|Where|Needs|
|-|-|
|Local|`UseSubdomain("localhost", ...)`: browsers send `acme.localhost` to this machine; `https://acme.localhost:7180`. The development certificate is for `localhost`: accept the warning once. Tests: any host name|
|DNS|A wildcard record `*.app.com` to the host (`CNAME`, or `A`)|
|Certificate|A wildcard certificate `*.app.com`: one level (`acme.app.com`, not `a.b.app.com`). App Service managed certificates have no wildcard: bring one from Key Vault, or terminate TLS at Front Door|
|Host|`AllowedHosts`: `app.com;*.app.com`; behind a proxy forward the host (`UseForwardedHeaders` with `XForwardedHost`)|
|Sign-in|The cookie belongs to one host name: a sign-in per tenant. Each subdomain registers its own redirect URIs at the identity provider (Entra ID: no wildcards) until #246|

## Use
```csharp
// A resolver of the app: only reads the request; the framework does the lookup, 404, conflict and membership
builder.AddModeratoMultiTenancy(tenants => tenants.UseResolver<PartnerKeyTenantResolver>());

internal sealed class PartnerKeyTenantResolver(
    IPartnerKeys keys
) : ITenantResolver
{
    public async ValueTask<TenantReference?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
        context.Request.Headers["partner-key"].FirstOrDefault() is { } key
        && await keys.FindTenantAsync(key, cancellationToken) is { } tenantId
            ? TenantReference.ById(tenantId)       // or BySlug(slug, renamed => url) to redirect after a rename
            : null;                                // this request does not name a tenant this way
}

// Webhook: anonymous, no tenant from the request; the payload names it
app.MapPost("/webhooks/payments",
        async ([FromBody] PaymentNotification notification, [FromServices] TenantSelection tenant, CancellationToken cancellationToken) =>
        {
            if (!await tenant.TrySelectAsync(notification.TenantId, cancellationToken))
                return TypedResults.NotFound();

            ...   // runs in the payload's tenant from here
        })
   .AllowAnonymous()
   .SkipTenantResolution();
```

## Behaviour
|Case|Result|
|-|-|
|A catalog tenant the signed-in user belongs to|Request runs in that tenant (`ITenantContext`); its log lines carry `TenantId` and `TenantSlug`|
|Anonymous request|The tenant it names, else host scope; authorization answers 401 on protected endpoints|
|Signed in, no tenant|403 `tenancy.tenant-required`; `/config.json` and `/bff/*` still answer, the shell shows a message ([Bff](Moderato.AspNetCore.Bff.md))|
|Unknown tenant, or the user does not belong to it|404 `tenancy.tenant-unknown`: the same answer, so nobody finds out which tenants exist. With the BFF, no session in it: 401|
|Two resolvers name different tenants|400 `tenancy.tenant-conflict`|
|Former slug after a rename that still redirects|307 to the same page with the new slug (path, subdomain)|
|Suspended tenant|403 `tenancy.tenant-suspended`, whatever the credential (session, token, key)|
|Endpoint or group with `SkipTenantResolution()`|Host scope until `TenantSelection.TrySelectAsync`; for webhooks|
|Endpoint or group with `AllowPlatformUser()`|A request that names a tenant: as always. Without one, a user without any tenant runs in host scope instead of 403; a user of a tenant keeps the 403. For a screen that serves both, such as users and the own account (identity module)|
|Endpoint or group with `RequirePlatformUser()`|Host scope, for users of the platform only: a user of a tenant gets 403 `tenancy.platform-user-required`, whatever the permissions. Tenant management and cross-tenant administration; next to `RequireAuthorization(permission)`|
|`TrySelectAsync` with an invalid or unknown ID, or a suspended tenant|`false`, tenant not set: answer 404|
|Signed in|`ICurrentUser.UserId` = first of `UserIdClaimTypes` the principal has|
|No client ID, or a BFF session|`ICurrentOrigin`: the app itself over `web`, with the session ID|
|Token with a client ID|`ICurrentOrigin`: that client over `api`; over `mobile` when `ClientChannels` says so|
|Endpoint or group with `.WithWorkChannel(WorkChannels.Mcp)`|That channel, whoever calls|

- The user lives here, not in its own package: every API host that resolves the request context references this package (`Moderato.Layer.Api`); `Moderato.Context` stays host-neutral.
- An own limit per client address: key it with `ClientAddress.LimitKeyOf(context.Connection.RemoteIpAddress)`. An IPv6 /64 network counts as one address, as in the framework's limits.

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`TenantResolutionOptions.ClaimType`|`tenant_id`|Claim with the tenant ids of the user (test sign-in: `TestAuthenticationOptions.TenantIdClaimType`)|
|`TenantResolutionOptions.ReservedNames`|`.well-known`, `account`, `api`, `assets`, `bff`, `connect`, `health`, `mcp`, `openapi`, `scalar`, `sign-in-refused`, `www`|Never a tenant: as subdomain, and as first segment with `/{tenant}`. Add the app's own|
|`CurrentUserOptions.UserIdClaimTypes`|`NameIdentifier`, `sub`|Tried in order; Entra ID object ID: put `oid` first|
|`WorkOriginOptions.Application`|host's application name|Name of the app itself in the audit log|
|`WorkOriginOptions.ClientIdClaimTypes`|`client_id`, `azp`, `appid`|Client ID of a token, tried in order|
|`WorkOriginOptions.ClientChannels`|empty|`["tickets-app"] = WorkChannels.Mobile`|
|`WorkOriginOptions.ChannelClaimType`|none; `AddAuthorizationServerModule` sets it|Channel of a token's application; `ClientChannels` goes first|
|`WorkOriginOptions.ActingForUserIdClaimType`|`acting_for`|User the caller (an AI) acts for|
|`WorkOriginOptions.SessionIdClaimType`|none; `AddModeratoBff` sets `bff_sid`|Session ID|

Problem codes: `TenancyProblemCodes`; written through `IProblemDetailsService`; translated (en, nl, fr, de) by Moderato.AspNetCore.ProblemDetails when registered, in the culture known at that point (run `UseRequestLocalization` before tenant resolution for `Accept-Language`). Also translated: `tenancy.tenant-slug-invalid` (`InvalidTenantSlugError` from `TenantSlug.Create`, 400).

## Rules
- [Multitenancy](../../dotnet-backend/references/multitenancy.md) · [Security: 403 vs 404](../../../../moderato-engineering/skills/security/SKILL.md)
