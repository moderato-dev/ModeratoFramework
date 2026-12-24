# Moderato.Auditing.Abstractions

For Application (handlers) and Module code: `IAuditScopeFactory` and `IAuditScope` (ADR-0004). References [Moderato.Auditing.Primitives](Moderato.Auditing.Primitives.md) (`AuditLevel`, `AuditValue`, the record model); the runtime ports (`IAuditContext`, `IAuditPolicy`, `AuditFieldMode`, `IAuditRecordSink`) live in [Moderato.Auditing](Moderato.Auditing.md).

## Install
1. `<PackageReference Include="Moderato.Auditing.Abstractions" />` (or via `Moderato.Layer.Application`)
2. No registration; the implementation is [Moderato.Auditing](Moderato.Auditing.md).

## Use
```csharp
// Handler (or .Audited("audit.accounts.opened") on the endpoint)
using var scope = scopes.Begin("audit.accounts.opened",
    new Dictionary<string, AuditValue> { ["accountName"] = "Holiday savings" });

// App-specific data the framework has no field for: on every record saved after it, also in the messages and jobs of the scope
scopes.Current?.Extend("aiModel", model.Name);
```

## Types
|Type|Meaning|
|-|-|
|`IAuditScopeFactory`|`Begin(key, parameters?)`: current until disposed; child of the current scope. `Current`: the innermost open scope|
|`IAuditScope : IDisposable`|`Id`, `ParentId`, `Key`, `Parameters`, `TraceId` (OTel trace at begin), `Extensions` + `Extend(name, value)`: app-specific data, below|

## Rules
- [Audit and personal data](../../dotnet-backend/references/audit.md)
- ADR-0004 (audit via module outbox)
