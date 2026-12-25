# Moderato.Context

Carries the ambient context (trace, culture, user, origin, tenant, audit scope) across a hop where the DI scope ends: an outbox message, a job, an outbound call. Used by Messaging, Jobs and Http; host-neutral.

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
|`ICurrentUser`|`string? UserId` of the scope; `null` = anonymous or system work, then `SystemActor` says what does it and `TriggeredByUserId` which user started it. `ClaimsPrincipal Principal`: what a handler authorizes ([Moderato.Authorization](Moderato.Authorization.md))|
|`CurrentUserAccessor`|Scoped, settable `ICurrentUser`: `Set(userId)`, or `Set(userId, principal)` (the ASP.NET Core adapter, from the request's principal); `RunAsSystem(actor)` for work without a user|
|`IUserNames`|The names of users by ID, for a screen such as the audit log: `FindAsync(userIds, ct)`, `SearchAsync(search, maxCount, ct)`. The identity module registers it; users elsewhere: register your own. Checks no permission|
|`SystemActors`|Names (max 128): `Job(name)` → `system:job:…`, `Handler(subscription)` → `system:handler:…`, `Integration("github")` → `integration:github`, `Migrator` = `system:migrator`; `Find(principal)`|
|`IContextGate`|`IsOpenAsync(headers, ct)`: may this work run now? `false` = the outbox relay and the job runtime keep it and ask again after a minute, without counting an attempt; `services.AddContextGate(factory)`|
|`ContextGates`|For such runtimes: `scope.AreContextGatesOpenAsync(headers, ct)`, `RecheckDelay` (1 minute)|
|`ICurrentOrigin` · `WorkOrigin`|Where the work comes from: `Application` (the app itself or a client ID), `Channel`, `SessionId`, `UnitId`, `ActingForUserId`; `WorkOrigin.None` = system work|
|`CurrentOriginAccessor`|Scoped, settable `ICurrentOrigin`: `Set(accessor.Origin with { UnitId = unitId })`. The ASP.NET Core adapter fills it ([Moderato.AspNetCore.MultiTenancy](Moderato.AspNetCore.MultiTenancy.md))|
|`WorkChannels`|`Web`, `Api`, `Mobile`, `Mcp`|

## Headers
|Constant|Header|Carrier|
|-|-|-|
|`TraceParent` · `TraceState`|`traceparent` · `tracestate`|Built in: W3C, from `Activity.Current`; never baggage|
|`Culture` · `UICulture`|`culture` · `ui-culture`|Built in: `CultureInfo.CurrentCulture` / `CurrentUICulture`|
|`UserId`|`user-id`|Built in: `ICurrentUser.UserId`, never a token|
|`SystemActor` · `TriggeredByUserId`|`system-actor` · `triggered-by-user-id`|Built in: of `ICurrentUser`, only the parts that are set|
|`OriginApplication` · `OriginChannel` · `OriginSessionId` · `OriginUnitId` · `OriginActingForUserId`|`origin-application` · `origin-channel` · `origin-session-id` · `origin-unit-id` · `origin-acting-for-user-id`|Built in: `ICurrentOrigin.Origin`, only the parts that are set|
|`TenantId`|`tenant-id`|`Moderato.MultiTenancy`: the GUID, never the slug|
|`AuditScopeId` · `AuditScopeKey` · `AuditScopeParameters` · `AuditScopeExtensions`|`audit-scope-id` · `audit-scope-key` · `audit-scope-parameters` · `audit-scope-extensions`|`Moderato.Auditing`|

## Behaviour
|Case|Result|
|-|-|
|Carrier order|Registration order: trace, culture, user, origin (`AddModeratoContext`), then tenant, audit scope|
|A carrier's `Restore` throws|Carriers restored before it are undone, exception rethrown|
|Restore disposed twice|Undone once|
|Trace restored|New `Consumer` activity `context.restore`, remote parent = captured span; stopped on dispose. No activity when no listener samples `Moderato.Context`|
|No or invalid `traceparent`|No activity|
|Unknown culture name|Current culture kept|
|User or tenant restored|Set on the new scope; ends with the scope|
|`CurrentUserAccessor.Set` with another user or principal|`InvalidOperationException` (a scope has one user)|
|`Principal` over HTTP|A copy of the request's principal, permission claims included, plus one identity with `moderato:user-id` = `UserId` (an app on `oid` gets the same owner answer on every edge); `HttpContext.User` and the session stay unchanged|
|Message handler or job (ADR-0068)|Runs as its system actor, the framework calls `RunAsSystem`: `UserId` `null`, `TriggeredByUserId` = the user behind it, also over several hops|
|`RunAsSystem` in a scope with a user|That user becomes `TriggeredByUserId`; their claims are gone. `Set` afterwards throws|
|A token with a claim that names a system actor|Ignored: only `RunAsSystem` and the headers of our own messages and jobs make one|
|`Principal` without a user|Anonymous|
|Same carrier type added twice|Registered once|

## Rules
- [Observability](../../../../moderato-engineering/skills/observability/SKILL.md)
- [Architecture: events, jobs](../../dotnet-backend/references/architecture.md)
- A hosted service or webhook: a scope of its own, its tenant, then `RunAsSystem(SystemActors.Integration("github"))` before the use case; else it is anonymous and refused.
- Never tokens in messages or the outbox: pass the user ID.
