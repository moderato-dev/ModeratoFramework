# Moderato.Auditing.Abstractions

For Application (handlers) and Module code: `IAuditScopeFactory`, `IAuditScope`, `IAuditRecorder` and `ISecurityEventRecorder` (ADR-0004). References [Moderato.Auditing.Primitives](Moderato.Auditing.Primitives.md) (`AuditLevel`, `AuditValue`, the record model); the runtime ports (`IAuditContext`, `IAuditPolicy`, `AuditFieldMode`, `IAuditRecordSink`) live in [Moderato.Auditing](Moderato.Auditing.md).

## Install
1. `<PackageReference Include="Moderato.Auditing.Abstractions" />` (or via `Moderato.Layer.Application`)
2. No registration; the implementation is [Moderato.Auditing](Moderato.Auditing.md).

## Use
```csharp
// Command handler (IAuditScopeFactory audits), right before the save (MOD0803)
using var audit = audits.Begin("audit.accounts.opened", ("accountName", account.Name.Value));

// App-specific data the framework has no field for: on every record saved after it, also in the messages and jobs of the scope
audit.Extend("aiModel", model.Name);

// One event without a changed entity ([FromKeyedServices("banking")] IAuditRecorder audit): saved with the use case
audit.Record("audit.statements.exported", new Dictionary<string, AuditValue> { ["pages"] = 3 },
    subject: new AuditSubject("customer", "17"));
```

## Types
|Type|Meaning|
|-|-|
|`IAuditScopeFactory`|`Begin(key, (name, value), …)`: a change; `Begin(key, parameters?, category = Change)`: another category. Current until disposed; child of the current scope. `Current`: the innermost open scope|
|`IAuditScope : IDisposable`|`Id`, `ParentId`, `Key`, `Category`, `Parameters`, `TraceId` (OTel trace at begin), `Extensions` + `Extend(name, value)`: app-specific data, below|
|`IAuditRecorder` (keyed per module)|`Record(key, parameters?, category = Custom, subject?)`: with the module's next save. `RecordAndSaveAsync(...)`: at once, in a scope of its own; other pending changes stay pending. `RecordCurrentScopeAndSaveAsync(entityType, entityId?)`: one read record of the current scope at once, own small transaction, throws when it cannot be stored (used by `.AuditedRead`)|
|`ISecurityEventRecorder`|`RecordAsync(SecurityEvent, ct)`: at once, also when the request fails. Implemented by [Moderato.Modules.Identity](Moderato.Modules.Identity.md); without it nothing is recorded (`GetService`)|
|`SecurityEvent(Key)`|`AccountUserId` (whose account), `UserId` (who did it), `TenantId`, `SessionId`, `Channel`, `Parameters`. IDs only, never what somebody typed|
|`SecurityEventKeys`|`SignedIn`, `SignInFailed`, `SignedOut`, `SignedOutEverywhere`, `RolesChanged`, `TenantSuspended`, `TenantResumed` (recorded by the framework); `KeyCreated`, `KeyRevoked`, `ConsentGiven`, `ConsentWithdrawn` (for the feature that has them)|

## Rules
- [Audit and personal data](../../dotnet-backend/references/audit.md)
- ADR-0004 (audit via module outbox)
