# Moderato.Auditing.Abstractions

The audit model of ADR-0004: scopes (business action key + typed parameters), records with field changes, levels, and the sink port a module's persistence implements. BCL only; keys and typed values, never translated text.

## Install
1. `<PackageReference Include="Moderato.Auditing.Abstractions" />` (or via `Moderato.Layer.Application`)
2. No registration; the implementation is [Moderato.Auditing](Moderato.Auditing.md).

## Use
```csharp
// Handler (or .Audited("audit.accounts.opened") on the endpoint)
using var scope = scopes.Begin("audit.accounts.opened",
    new Dictionary<string, AuditValue> { ["accountName"] = "Holiday savings" });

// Infrastructure: current scope (null outside one) + policy → record → module outbox via the sink
sink.Add(new AuditRecord
{
    Id = Guid.CreateVersion7(Now),
    ScopeId = new AuditScopeId(Guid.CreateVersion7(Now)),   // scope.Id; also ParentScopeId, TraceId
    ScopeKey = "audit.accounts.renamed",
    ScopeParameters = new Dictionary<string, AuditValue> { ["accountName"] = "Holiday savings" },
    UserId = "user-42",
    TenantId = "acme",
    OccurredAt = Now,
    ModuleName = "banking",
    EntityType = "account",
    EntityId = "0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47",
    Action = AuditAction.Changed,
    Changes = [new AuditFieldChange("name", "Savings", "Holiday savings"), AuditFieldChange.ValueExcluded("iban")],
});
```

## Types
|Type|Meaning|
|-|-|
|`IAuditScopeFactory`|`Begin(key, parameters?)`: current until disposed; child of the current scope|
|`IAuditContext`|`Current`: innermost open scope of this flow|
|`IAuditScope : IDisposable`|`Id`, `ParentId`, `Key`, `Parameters`, `TraceId` (OTel trace at begin)|
|`AuditScopeId`|`readonly record struct` over a v7 `Guid`; `New(TimeProvider)`, `IParsable`, formats as `D`; never empty|
|`AuditValue`|Typed value: implicit from `string`, `long` (and `int`), `decimal`, `bool`, `Guid`, `DateTimeOffset`, `DateOnly`; `Kind` + `Value`|
|`AuditValueKind`|`Text`, `WholeNumber`, `Number`, `Flag`, `Identifier`, `Timestamp`, `Date`|
|`AuditRecord`|One fact about one entity: record ID (relay idempotency), scope, who (user ID only), when, tenant, module/entity type/ID, action, event key, changes|
|`AuditFieldChange(Field, OldValue?, NewValue?)`|`ValueExcluded(field)`: field only, `IsValueExcluded`|
|`AuditAction`|`Created`, `Changed`, `Deleted`, `Read`|
|`AuditLevel`|`Off` < `Basic` (who/when) < `Full` (+ field changes) < `Reads` (+ reads)|
|`AuditFieldMode`|`Recorded` (default), `ValueExcluded` (personal data), `Ignored`|
|`IAuditPolicy`|`GetLevel(moduleName, entityType)`, `GetFieldMode(moduleName, entityType, field)`|
|`IAuditRecordSink`|`void Add(AuditRecord)`: enlists in the module's outbox; the save commits (same transaction)|

## Behaviour
|Case|Result|
|-|-|
|`AuditValue.FromString(null)`|`ArgumentNullException`|
|`7` vs `7m`|Different values (`WholeNumber` vs `Number`)|
|`new AuditScopeId(Guid.Empty)`|`ArgumentException`|
|Strongly typed ID or enum as value|Pass `id.Value` or `status.ToString()`|

## Rules
- [Audit and personal data](../../dotnet-backend/references/audit.md)
- ADR-0004 (audit via module outbox)
