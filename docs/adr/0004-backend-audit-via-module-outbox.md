# ADR-0004: Audit via module outbox

Accepted · backend · 2026-12-07

## Context
- Audit must be queryable centrally, per user and per object; never miss or invent a change.
- Modules may later become services with own databases.

## Decision
- Audit scope = business action (key + typed parameters), like an OTel activity; ambient context.
- The command handler begins the scope, right before the save, with values of loaded and checked objects (#547; amends the declarative `.Audited(...)` on the endpoint, removed). A job or another module that calls the handler is audited as well; scopes nest. MOD0803 guards it: a missing audit line is a real error. `.AuditedRead` stays on the endpoint: what was shown is known there.
- Field changes: repository snapshot diff + domain event meaning, children of the scope.
- An aggregate has one record per save: its child rows are in it with old and new values (#226), as deep and as closed as the policy of the aggregate says. A record per row would lose the business meaning and flood the log.
- Each module writes audit records to **its own outbox in the same transaction**.
- Relay → central audit module: at least once, idempotent on record ID. In-process now, broker later; only the transport adapter changes.
- Wire contract: `<module>.audit-recorded.v1` (`AuditRecordedIntegrationEvent`, BCL-only, keys and typed values only; amended by ADR-0042: in `Moderato.Auditing.Primitives`, no longer in `Moderato.Modules.Audit.Contracts`); the host subscribes the audit module to the modules it lists (`AddAuditModule(a => a.AuditedModules(...))`).
- The audit module is not tenant-isolated: records of host work have no tenant, so it has its own nullable tenant column, checks the tenant on write and filters on read. Own schema, DbContext, outbox/inbox like any module.
- Indexed on scope/trace, user, object. Levels per module/entity/field; read auditing configurable.
- Every record says where it came from (#314): application, channel, unit, acting-for user, session. IP address and device stay on the session. App-specific data goes in the record's extensions, never in a framework column.
- One model for everything recorded (#315): a category (`change`, `read`, `security`, `custom`) on scope and record, for entity changes and for events without an entity (`IAuditRecorder`).
- Rights are per module: one for its changes and custom events, one for who read what. Security events belong to the identity module with their own right, within the tenant. A view for the platform and one for the user's own events exist only when the app adds them.
- A failed sign-in stores a known user by ID; for an unknown name only that it failed: people type passwords in the name field.
- A module depends on `Moderato.Auditing` and its `.Primitives`, never on the audit module, not even its contracts (MOD0502): it can move to another process.
- Append-only by database permissions (#318): `DENY UPDATE, DELETE … TO public`, so no app names its identity and none can forget it. Adding a period goes through a procedure with the owner's rights; the app itself may alter nothing.
- Split by month on the time of the change (#318): partitions in the same table, the last one open-ended so writing never stops. Cold storage later (#508).
- Privacy: restricted access, configurable retention, per-field value exclusion.

## Rejected
|Alternative|Why|
|-|-|
|Scope on the write endpoint (`.Audited`)|Values of the raw request, before anything is loaded or checked; no audit for a job or another module (#547)|
|Central audit table in same transaction|Breaks with separate databases|
|One right for all records|Whoever may see changes of one module would also see who read a file and every sign-in|
|A table per period|The search would need a view over all of them, a missing table stops writing|
|Append-only only in code|A script or a bug with the identity of the app could still change records|
|Log-based audit|No transactional guarantee|

## Consequences
- Eventually consistent (seconds), never lost. Provided by `Moderato.Modules.Audit` (+ `.Contracts`).
