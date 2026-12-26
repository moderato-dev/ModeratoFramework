# Moderato.Auditing.Primitives

For Domain.Shared, Module, contracts and messages (producers and the audit module): the audit record model and its wire contract (ADR-0004, level 0 per ADR-0042). Keys and typed values, never translated text. No app contract uses it; app code gets `AuditLevel` and `AuditValue` through [Moderato.Auditing.Abstractions](Moderato.Auditing.Abstractions.md).

## Install
1. Arrives with `Moderato.Auditing.Abstractions`; [Moderato.Modules.Audit.Contracts](Moderato.Modules.Audit.Contracts.md) references it directly.
2. Nothing to register: types only. References `Moderato.Contracts` (`IIntegrationEvent`).

## Use
```csharp
// Producer (Moderato.Auditing.EntityFrameworkCore): current scope + policy → record → IAuditRecordSink (Moderato.Auditing)
sink.Add(new AuditRecord
{
    Id = Guid.CreateVersion7(Now),
    ScopeId = new AuditScopeId(Guid.CreateVersion7(Now)),   // scope.Id; also ParentScopeId, TraceId
    ScopeKey = "audit.accounts.renamed",
    ScopeParameters = new Dictionary<string, AuditValue> { ["accountName"] = "Holiday savings" },
    UserId = "user-42",
    TenantId = Guid.Parse("0193f000-0000-7000-8000-00000000000a"),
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
|`AuditScopeId`|`readonly record struct` over a v7 `Guid`; `New(TimeProvider)`, `IParsable`, formats as `D`; never empty|
|`AuditValue`|Typed value: implicit from `string`, `long` (and `int`), `decimal`, `bool`, `Guid`, `DateTimeOffset`, `DateOnly`; `Kind` + `Value`|
|`AuditValueKind`|`Text`, `WholeNumber`, `Number`, `Flag`, `Identifier`, `Timestamp`, `Date`|
|`AuditRecord`|One fact, mostly about one entity: record ID (relay idempotency), scope, category, who (user ID, or the system actor and the user who triggered it), origin (application, channel, unit, acting-for user, session), when, tenant, module/entity type/ID, action, event key, changes, extensions (app data)|
|`AuditFieldChange(Field, OldValue?, NewValue?)`|`ValueExcluded(field)`: field only, `IsValueExcluded`; `Row`: the child row it is about, else `null`|
|`AuditChildRow(Id?, Action)`|A child row of the aggregate (an order line): its ID within the aggregate, created, changed or deleted|
|`AuditAction`|`Created`, `Changed`, `Deleted`, `Read`, `Recorded` (an event, not a change)|
|`AuditCategory`|`Change`, `Read`, `Security`, `Custom`: who may read the record|
|`AuditSubject(EntityType, EntityId)`|What a recorded event is about|
|`AuditLevel`|`Off` < `Basic` (who/when) < `Full` (+ field changes) < `Reads` (+ reads)|

|`AuditRecordedIntegrationEvent`|Wire contract of `<module>.audit-recorded.v1`: `From(AuditRecord)`, `ToAuditRecord()`, `MessageTypeOf(module)`; not sealed (the publisher derives one CLR type per module)|
|`AuditWireValue` · `AuditWireFieldChange`|Typed value (`kind` + invariant `value`) · field change (old/new or `isValueExcluded`, `row`)|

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
