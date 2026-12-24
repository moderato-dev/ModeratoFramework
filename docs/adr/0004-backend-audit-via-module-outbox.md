# ADR-0004: Audit via module outbox

Accepted · backend · 2026-12-07

## Context
- Audit must be queryable centrally, per user and per object; never miss or invent a change.
- Modules may later become services with own databases.

## Decision
- Audit scope = business action (key + typed parameters), like an OTel activity; declarative `.Audited(...)` or explicit; ambient context.
- Field changes: repository snapshot diff + domain event meaning, children of the scope.
- Each module writes audit records to **its own outbox in the same transaction**.
- Relay → central audit module: at least once, idempotent on record ID. In-process now, broker later; only the transport adapter changes.
- Wire contract: `<module>.audit-recorded.v1` (`AuditRecordedIntegrationEvent`, BCL-only, keys and typed values only; amended by ADR-0042: in `Moderato.Auditing.Primitives`, no longer in `Moderato.Modules.Audit.Contracts`); the host subscribes the audit module to the modules it lists (`AddAuditModule(a => a.AuditedModules(...))`).
- The audit module is not tenant-isolated: records of host work have no tenant, so it has its own nullable tenant column, checks the tenant on write and filters on read. Own schema, DbContext, outbox/inbox like any module.
- Indexed on scope/trace, user, object. Levels per module/entity/field; read auditing configurable.
- Every record says where it came from (#314): application, channel, unit, acting-for user, session. IP address and device stay on the session. App-specific data goes in the record's extensions, never in a framework column.
- Privacy: restricted access, configurable retention, per-field value exclusion.

## Rejected
|Alternative|Why|
|-|-|
|Central audit table in same transaction|Breaks with separate databases|
|Log-based audit|No transactional guarantee|

## Consequences
- Eventually consistent (seconds), never lost. Provided by `Moderato.Modules.Audit` (+ `.Contracts`).
