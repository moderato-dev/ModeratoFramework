# Moderato.Modules.Audit.Contracts

For hosts and clients of the audit module (BCL-only): the query, item and permission of `QUERY /api/moderato/audit/records`. The wire contract audited modules publish (`AuditRecordedIntegrationEvent`) lives in [Moderato.Auditing.Primitives](Moderato.Auditing.Primitives.md) (ADR-0042).

## Install
1. `<PackageReference Include="Moderato.Modules.Audit.Contracts" />`; arrives with [Moderato.Modules.Audit](Moderato.Modules.Audit.md).
2. Nothing to register: types only. References `Moderato.Contracts` and `Moderato.Auditing.Primitives`.

## Use
```json
// QUERY /api/moderato/audit/records (src/dotnet/Modules/Audit/Moderato.Modules.Audit.Contracts.Tests/TheAuditRecordsQuery.cs)
{ "module": "banking", "entityType": "customer", "entityId": "17", "userId": "user-42",
  "scopeId": "0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47", "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "occurredFrom": "2026-12-01T00:00:00+00:00", "occurredBefore": "2026-12-11T00:00:00+00:00", "action": "changed",
  "page": 2, "pageSize": 10 }
```

|Type|Meaning|
|-|-|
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
