# Moderato.Auditing

For the Module project and the host: the ambient audit scope (`AsyncLocal`), its context carrier for messages and jobs, and the explicit per-module audit policy (entity levels, personal-data fields). Host-neutral.

## Install
1. `<PackageReference Include="Moderato.Auditing" />`
2. Host: `services.AddModeratoAuditing()`.
3. Each module, in `Install`: `services.AddAuditPolicy(Name, level, ...)`.

## Use
```csharp
// Banking.Module: personal-data fields are configured here, outside the domain
services.AddAuditPolicy("banking", AuditLevel.Basic, banking => banking
    .Entity("account", AuditLevel.Full, account => account
        .ExcludeValue("iban")       // change recorded, values not
        .Ignore("lastSeenAt"))      // not audited
    .Entity("statement", AuditLevel.Reads));

// Scopes nest: a synchronous call inside a scope becomes its child
using var parent = scopes.Begin("audit.accounts.opened");
using var child = scopes.Begin("audit.customers.checked");   // child.ParentId == parent.Id
```

|Registration|Lifetime|
|-|-|
|`IAuditContext`, `IAuditScopeFactory` (same instance)|Singleton; state is `AsyncLocal`|
|`IAuditPolicy` (all `AddAuditPolicy` calls)|Singleton|
|Audit scope carrier (after trace, culture, user, origin; calls `AddModeratoContext`)|Scoped|
|`TimeProvider`|`TimeProvider.System` unless one is registered|

## Runtime ports
Used by `Moderato.Auditing.EntityFrameworkCore` and `Moderato.Auditing.AspNetCore`; app code never calls them (ADR-0042).

|Type|Meaning|
|-|-|
|`IAuditContext`|`Current`: innermost open scope of this flow|
|`AuditFieldMode`|`Recorded` (default), `ValueExcluded` (personal data), `Ignored`|
|`IAuditPolicy`|`GetLevel(moduleName, entityType)`, `GetFieldMode(moduleName, entityType, field)`|
|`IAuditRecordSink`|`void Add(AuditRecord)`: enlists in the module's outbox; the save commits (same transaction)|

## Behaviour
|Case|Result|
|-|-|
|Key not `audit.<something>`|`ArgumentException`|
|Empty parameter name|`ArgumentException`|
|Parameters changed after `Begin`|Scope keeps its copy|
|Scope disposed|Its parent becomes current; disposing twice or out of order changes nothing else|
|Awaited calls, tasks started inside|See the scope; flows started before it do not|
|`TraceId`|`Activity.Current` trace ID at begin, `null` outside a trace|
|`Extend(name, value)`|On records saved from then on, not on earlier ones; the last value wins; inherited by scopes begun after it|
|Captured|`audit-scope-id`, `audit-scope-key`, `audit-scope-category`, `audit-scope-parameters` and `audit-scope-extensions` of the current scope; nothing outside a scope|
|Restored|New child scope: same key, parameters, category and extensions, `ParentId` = captured ID; ends on dispose|
|Invalid ID or extensions, or ID without a valid key|`FormatException` on restore|
|Module without policy · entity without config · field without config|`Basic` · module level · `Recorded`|
|Module, entity or field configured twice|`InvalidOperationException` · `ArgumentException` · `ArgumentException`|

Records are written by the persistence package (`Moderato.Auditing.EntityFrameworkCore`) through `IAuditRecordSink`.

## Rules
- [Audit and personal data](../../dotnet-backend/references/audit.md)
- ADR-0004 (audit via module outbox)
