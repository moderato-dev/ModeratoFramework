# Moderato.Modules.Audit.Contracts

For hosts and clients of the audit module (BCL-only): the query, item and permissions of `QUERY /api/moderato/audit/records` and the security event views. The wire contract audited modules publish (`AuditRecordedIntegrationEvent`) lives in [Moderato.Auditing.Primitives](Moderato.Auditing.Primitives.md) (ADR-0042).

## Install
1. `<PackageReference Include="Moderato.Modules.Audit.Contracts" />`; arrives with [Moderato.Modules.Audit](Moderato.Modules.Audit.md).
2. Nothing to register: types only. References `Moderato.Contracts` and `Moderato.Auditing.Primitives`.

## Use
```json
// QUERY /api/moderato/audit/records (src/dotnet/Modules/Audit/Moderato.Modules.Audit.Contracts.Tests/TheAuditRecordsQuery.cs)
{ "application": "assistant", "channel": "mcp", "unitId": "0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48",
  "actingForUserId": "user-7", "sessionId": "session-1", "systemActor": "system:migrator", "triggeredByUserId": "user-8", "module": "banking", "entityType": "customer", "entityId": "17", "userId": "user-42",
  "scopeId": "0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47", "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "occurredFrom": "2026-12-01T00:00:00+00:00", "occurredBefore": "2026-12-11T00:00:00+00:00", "action": "changed",
  "page": 2, "pageSize": 10 }
```

|Type|Meaning|
|-|-|
|`AuditRecordsQuery : PageRequest`|Filters, all optional, combined: `module`, `entityType`, `entityId`, `userId`, `systemActor`, `triggeredByUserId`, `application`, `channel`, `unitId`, `actingForUserId`, `sessionId`, `scopeId`, `traceId`, `occurredFrom` (inclusive), `occurredBefore` (exclusive), `category`, `action`|
|`AuditRecordItem`|One record: IDs, scope key + typed parameters, trace, user, system actor and who triggered it, origin (application, channel, unit, acting-for user, session), names of users and unit if known, `occurredAt`, module, entity type/ID, action, event key, changes, extensions, category, tenant|
|`AuditScopeTree`|`GET /api/moderato/audit/scopes/{scopeId}/tree`: `rootScopeId`, `records` (nest them on `parentScopeId`), `isTruncated`|
|`AuditAccess` · `AuditFilterOptions`|What the caller may see: `modules`, `hasUnits`, `hasUserNames` · the units or users to filter on: `items` (`id`, `name`), `hasMore`|
|`AuditPermissions.SecurityRead` · `PlatformSecurityRead`|`identity.audit.read-security` · `identity.audit.read-platform-security` (users without a tenant only); the two rights per audited module are in [Moderato.Modules.Audit](Moderato.Modules.Audit.md)|

## Configure
|Validation|Rule|
|-|-|
|`module`, `entityType`|≤ 100 characters|
|`entityId`, `application`|≤ 200 characters|
|`userId`, `systemActor`, `triggeredByUserId`, `actingForUserId`, `sessionId`|≤ 128 characters|
|`channel`|≤ 32 characters|
|`traceId`|32 lowercase hex characters|
|`category`|`change`, `read`, `security` or `custom`|
|`action`|`created`, `changed`, `deleted`, `read` or `recorded`|
|`page`, `pageSize`|As every `PageRequest`|

## Rules
- Keys and typed values only; the client translates scope keys, entity types and field keys.
- One definition: never copy these types. An app module references neither this package nor the audit module (MOD0502).
- [Audit](../../dotnet-backend/references/audit.md)
