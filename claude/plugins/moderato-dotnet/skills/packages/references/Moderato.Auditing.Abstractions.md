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
```

## Types
|Type|Meaning|
|-|-|
|`IAuditScopeFactory`|`Begin(key, parameters?)`: current until disposed; child of the current scope|
|`IAuditScope : IDisposable`|`Id`, `ParentId`, `Key`, `Parameters`, `TraceId` (OTel trace at begin)|

## Rules
- [Audit and personal data](../../dotnet-backend/references/audit.md)
- ADR-0004 (audit via module outbox)
