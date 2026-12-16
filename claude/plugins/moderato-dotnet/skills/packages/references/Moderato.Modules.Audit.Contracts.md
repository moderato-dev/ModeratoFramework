# Moderato.Modules.Audit.Contracts

The audit module's published language (BCL-only): the wire contract audited modules publish, and the query, item and permission of `QUERY /api/moderato/audit/records`.

## Install
1. `<PackageReference Include="Moderato.Modules.Audit.Contracts" />`; arrives with [Moderato.EntityFrameworkCore.Auditing](Moderato.EntityFrameworkCore.Auditing.md) (publisher) and [Moderato.Modules.Audit](Moderato.Modules.Audit.md) (consumer).
2. Nothing to register: types only. References `Moderato.Contracts` and `Moderato.Auditing.Abstractions`.

## Use
```json
// QUERY /api/moderato/audit/records (tests/Moderato.Modules.Audit.Contracts.Tests/TheAuditRecordsQuery.cs)
{ "module": "banking", "entityType": "customer", "entityId": "17", "userId": "user-42",
  "scopeId": "0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47", "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "occurredFrom": "2026-12-01T00:00:00+00:00", "occurredBefore": "2026-12-11T00:00:00+00:00", "action": "changed",
  "page": 2, "pageSize": 10 }
```

|Type|Meaning|
|-|-|
|`AuditRecordedIntegrationEvent`|Wire contract of `<module>.audit-recorded.v1`: `From(AuditRecord)`, `ToAuditRecord()`, `MessageTypeOf(module)`; not sealed (the publisher derives one CLR type per module)|
|`AuditWireValue` · `AuditWireFieldChange`|Typed value (`kind` + invariant `value`) · field change (old/new or `isValueExcluded`)|
|`AuditRecordsQuery : PageRequest`|Filters, all optional, combined: `module`, `entityType`, `entityId`, `userId`, `scopeId`, `traceId`, `occurredFrom` (inclusive), `occurredBefore` (exclusive), `action`|
|`AuditRecordItem`|One record: IDs, scope key + typed parameters, trace, user, `occurredAt`, module, entity type/ID, action, event key, changes. No tenant (always the caller's)|
|`AuditPermissions.RecordsRead` · `All`|`audit.records.read` · for `AddPermissions`|

## Configure
|Validation|Rule|
|-|-|
|`module`, `entityType`|≤ 100 characters|
|`entityId` · `userId`|≤ 200 · ≤ 128 characters|
|`traceId`|32 lowercase hex characters|
|`action`|`created`, `changed`, `deleted` or `read`|
|`page`, `pageSize`|As every `PageRequest`|

## Rules
- Keys and typed values only; the client translates scope keys, entity types and field keys.
- One definition: never copy these types into a module; reference this package.
- [Audit](../../dotnet-backend/references/audit.md)
