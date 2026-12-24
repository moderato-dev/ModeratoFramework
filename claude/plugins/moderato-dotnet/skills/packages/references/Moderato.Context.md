# Moderato.Context

Carries the ambient context (trace, culture, user, tenant, audit scope) across a hop where the DI scope ends: an outbox message, a job, an outbound call. Used by Messaging, Jobs and Http; host-neutral.

## Install
1. `<PackageReference Include="Moderato.Context" />` (or via `Moderato.Layer.Application`)
2. `services.AddModeratoContext()`; `AddModeratoMultiTenancy` and `AddModeratoAuditing` call it too.
3. OpenTelemetry: `tracing.AddSource(ContextTelemetry.ActivitySourceName)`.

## Use
```csharp
// Where work is scheduled or published (the request's scope)
var headers = scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();

// Where it runs: a NEW scope, before the handler
using var scope = provider.CreateScope();
using (scope.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(headers, scope.ServiceProvider))
{
    // handler runs here: Activity.Current, culture, ICurrentUser, tenant and audit scope are restored
}

// A carrier per concern; registered explicitly, runs in registration order
services.AddContextCarrier(provider => new FirstCarrier(provider.GetRequiredService<Log>()));
services.AddContextCarrier<TypeRegisteredCarrier>();
```

|Type|Meaning|
|-|-|
|`IContextCarrier`|`Capture(IDictionary<string,string> headers)`; `IDisposable Restore(headers, IServiceProvider scope)`|
|`IContextPropagator`|Runs all carriers: `Capture()` → headers; `Restore(...)` → undone in reverse order on dispose|
|`ContextHeaders`|Header names, see below|
|`ContextTelemetry`|`ActivitySourceName` = `Moderato.Context`, `RestoreActivityName` = `context.restore`|
|`ICurrentUser`|`string? UserId` of the scope; `null` = anonymous or system work. `ClaimsPrincipal Principal`: what a handler authorizes ([Moderato.Authorization](Moderato.Authorization.md))|
|`CurrentUserAccessor`|Scoped, settable `ICurrentUser`: `Set(userId)`, or `Set(userId, principal)` (the ASP.NET Core adapter, from the request's principal)|
|`IContextGate`|`IsOpenAsync(headers, ct)`: may this work run now? `false` = the outbox relay and the job runtime keep it and ask again after a minute, without counting an attempt; `services.AddContextGate(factory)`|
|`ContextGates`|For such runtimes: `scope.AreContextGatesOpenAsync(headers, ct)`, `RecheckDelay` (1 minute)|

## Headers
|Constant|Header|Carrier|
|-|-|-|
|`TraceParent` · `TraceState`|`traceparent` · `tracestate`|Built in: W3C, from `Activity.Current`; never baggage|
|`Culture` · `UICulture`|`culture` · `ui-culture`|Built in: `CultureInfo.CurrentCulture` / `CurrentUICulture`|
|`UserId`|`user-id`|Built in: `ICurrentUser.UserId`, never a token|
|`TenantId`|`tenant-id`|`Moderato.MultiTenancy`: the GUID, never the slug|
|`AuditScopeId` · `AuditScopeKey`|`audit-scope-id` · `audit-scope-key`|`Moderato.Auditing`|

## Behaviour
|Case|Result|
|-|-|
|Carrier order|Registration order: trace, culture, user (`AddModeratoContext`), then tenant, audit scope|
|A carrier's `Restore` throws|Carriers restored before it are undone, exception rethrown|
|Restore disposed twice|Undone once|
|Trace restored|New `Consumer` activity `context.restore`, remote parent = captured span; stopped on dispose. No activity when no listener samples `Moderato.Context`|
|No or invalid `traceparent`|No activity|
|Unknown culture name|Current culture kept|
|User or tenant restored|Set on the new scope; ends with the scope|
|`CurrentUserAccessor.Set` with another user or principal|`InvalidOperationException` (a scope has one user)|
|`Principal` over HTTP|A copy of the request's principal, permission claims included, plus one identity with `moderato:user-id` = `UserId` (an app on `oid` gets the same owner answer on every edge); `HttpContext.User` and the session stay unchanged|
|`Principal` in a message or job|One identity with only the user ID (`NameIdentifier`, `moderato:user-id`): permissions do not travel, so a permission rule denies there|
|`Principal` without a user|Anonymous|
|Same carrier type added twice|Registered once|

## Rules
- [Observability](../../../../moderato-engineering/skills/observability/SKILL.md)
- [Architecture: events, jobs](../../dotnet-backend/references/architecture.md)
- Never tokens in messages or the outbox: pass the user ID.
