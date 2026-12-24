# Moderato.AspNetCore.MultiTenancy

The request's user and tenant: fills `ICurrentUser` from the signed-in principal and resolves the tenant (claim `tenant_id` by default, or the project's `ITenantResolver`) into the scoped tenant context of [Moderato.MultiTenancy](Moderato.MultiTenancy.md), checked against `ITenantCatalog`.

## Install
1. `<PackageReference Include="Moderato.AspNetCore.MultiTenancy" />` (or via `Moderato.Layer.Api`)
2. Web host: `builder.AddModeratoDefaults(cultures)` ([Moderato.Hosting](Moderato.Hosting.md)) adds the current user; multi-tenant apps `builder.AddModeratoMultiTenancy()` (tenants from `Moderato:MultiTenancy:Tenants` + `AddModeratoTenantResolution()`), and `app.UseModerato()` puts both middlewares in place. By hand: `services.AddModeratoCurrentUser()`, `services.AddModeratoTenantResolution()` and an `ITenantCatalog` (`AddModeratoMultiTenancy(configuration)` or the tenant module's).

## Middleware order
`UseModerato()` adds them in this order; an ejected pipeline keeps it:
```csharp
app.UseExceptionHandler();          // problems for everything below
app.UseAuthentication();
app.UseModeratoCurrentUser();       // ICurrentUser = user ID claim; ICurrentOrigin = caller
app.UseModeratoTenantResolution();  // tenant context, 403/404
app.UseAuthorization();             // policies may read user and tenant
app.UseModeratoIdempotency();       // keys scoped per tenant + user; only authorized requests claim
// endpoints (audit scopes and If-Match are endpoint filters)
```

## Use
```csharp
// Default strategy: claim tenant_id. Another strategy per project:
services.AddModeratoTenantResolution<HeaderTenantResolver>(options => options.UnknownTenantStatusCode = 404);

public sealed class HeaderTenantResolver : ITenantResolver
{
    public ValueTask<string?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult<string?>(context.Request.Headers["X-Tenant"].FirstOrDefault());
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
|Signed in, claim `tenant_id` with the id (GUID) of a catalog tenant|Request runs in that tenant (`ITenantContext`); its log lines carry `TenantId` and `TenantSlug`|
|Anonymous request|Host scope; authorization answers 401 on protected endpoints|
|Signed in, no tenant|403 `tenancy.tenant-required`; `/config.json` and `/bff/*` still answer, the shell shows a message ([Bff](Moderato.AspNetCore.Bff.md))|
|Not a `TenantId` (a slug is not), or not in the catalog|403 `tenancy.tenant-unknown` (404 with `UnknownTenantStatusCode = 404`)|
|Endpoint or group with `SkipTenantResolution()`|Host scope until `TenantSelection.TrySelectAsync`; tenant management and cross-tenant administration use it too|
|`TrySelectAsync` with an invalid or unknown ID|`false`, tenant not set: answer 404|
|Signed in|`ICurrentUser.UserId` = first of `UserIdClaimTypes` the principal has|
|No client ID, or a BFF session|`ICurrentOrigin`: the app itself over `web`, with the session ID|
|Token with a client ID|`ICurrentOrigin`: that client over `api`; over `mobile` when `ClientChannels` says so|
|Endpoint or group with `.WithWorkChannel(WorkChannels.Mcp)`|That channel, whoever calls|

- 403 for the claim strategy: the tenant comes from the user's own token, nothing to hide. A client-chosen tenant (URL, header, host) → 404, and the resolver checks the user's membership (return `null` otherwise).
- The user lives here, not in its own package: every API host that resolves the request context references this package (`Moderato.Layer.Api`); `Moderato.Context` stays host-neutral.

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`TenantResolutionOptions.ClaimType`|`tenant_id`|Claim of the default resolver (test sign-in: `TestAuthenticationOptions.TenantIdClaimType`)|
|`TenantResolutionOptions.UnknownTenantStatusCode`|403|403 or 404 (validated on start)|
|`CurrentUserOptions.UserIdClaimTypes`|`NameIdentifier`, `sub`|Tried in order; Entra ID object ID: put `oid` first|
|`WorkOriginOptions.Application`|host's application name|Name of the app itself in the audit log|
|`WorkOriginOptions.ClientIdClaimTypes`|`client_id`, `azp`, `appid`|Client ID of a token, tried in order|
|`WorkOriginOptions.ClientChannels`|empty|`["tickets-app"] = WorkChannels.Mobile`|
|`WorkOriginOptions.ActingForUserIdClaimType`|`acting_for`|User the caller (an AI) acts for|
|`WorkOriginOptions.SessionIdClaimType`|none; `AddModeratoBff` sets `bff_sid`|Session ID|

Problem codes: `TenancyProblemCodes`; written through `IProblemDetailsService`; translated (en, nl, fr, de) by Moderato.AspNetCore.ProblemDetails when registered, in the culture known at that point (run `UseRequestLocalization` before tenant resolution for `Accept-Language`). Also translated: `tenancy.tenant-slug-invalid` (`InvalidTenantSlugError` from `TenantSlug.Create`, 400).

## Rules
- [Multitenancy](../../dotnet-backend/references/multitenancy.md) · [Security: 403 vs 404](../../../../moderato-engineering/skills/security/SKILL.md)
