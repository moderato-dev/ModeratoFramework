# Audit and personal data (ADR-0004)

## Scope
- Always: created/changed by and when, per aggregate (`HasAuditColumns()`).
- Full field history only where the domain needs it. Reads of sensitive data: configurable (`AuditedRead`), fail-closed: one record per action (ids shown, who, application, channel) is stored before the data is returned; if that fails, the read fails. A convention test finds endpoints that return such an entity without it (`AuditedReadConvention`).

## Audit scopes
1. Scope = business action: key + typed values (`audit.accounts.opened`, `{accountName}`); ambient (AsyncLocal). The handler begins it right before the save, with values of objects that are loaded and checked, so a job or another module that calls the handler is audited too (MOD0803):
   ```csharp
   using var audit = audits.Begin("audit.halls.layout-changed", ("hallName", hall.Name.Value), ("zones", hall.Layout.Zones.Count));

   var saved = await halls.SaveAsync(hall, cancellationToken);
   ```
   Nothing saved = nothing recorded. No personal data in the values.
2. Changes = children: the `SaveChanges` interceptor diffs registered rows (snapshot) into records.
   Child rows (`OwnsMany`) are in the record of their aggregate: "order 12 changed", scope `audit.orders.quantity-changed`, with
   `{ "field": "lines.quantity", "oldValue": 1, "newValue": 2, "row": { "id": "3", "action": "changed" } }` (values shortened). Never register a child row as an entity.
3. Scope ID, parent ID, OTel trace ID.
4. A scope inside a scope nests (`ParentId`): a handler that calls another one begins its own scope first, around the call (`SignUpOrganisationHandler`: `audit.organisations.signed-up` → `audit.halls.created`). Also across events and jobs: they carry the scope ID, key and parameters. A message handler or job that begins none reads as the sentence that caused it.
5. Stored as keys + typed parameters (field names too); translated on read. Every key has a translation (`audit.<area>.<action>`) that uses only values the action carries; a value that can be absent: also a text `<key>.short` without it (convention test `AuditKeysAreTranslated`); the [screen](../../packages/references/Moderato.Modules.Audit.md#screen) also reads `audit.entity.<type>` and `audit.field.<type>.<field>`.
6. Level per module/entity (`AddAuditPolicy(module, level, audit => audit.Entity("customer", AuditLevel.Full, c => c.ExcludeValue("name")))`) and per field; child rows follow their aggregate: `ExcludeValue("lines.price")`, `Ignore("lines")` (all of them; do so for collections of many rows).
7. Where it came from is filled in for you, over HTTP and in the messages and jobs after it: `application` (the app or a client ID), `channel` (`web`, `api`, `mobile`, `mcp`), unit, acting-for user (AI, impersonation), session. No IP or device: the session has them.
   Who did it: a user (`userId`), or a system actor (`systemActor`: `system:job:…`, `system:handler:…`, `integration:github`) with the user who started it (`triggeredByUserId`). `CreatedBy`/`ChangedBy` hold the user or the system actor; data a migration inserts: `system:migrator`.
8. Category per scope: `change` (default), `read` (`AuditedRead`), `security` (sign-ins, roles, keys, consent), `custom` (the app's own events). It decides who may read the record (below).
9. An event without a changed entity (an export, a key revoked): the module's `IAuditRecorder` (`[FromKeyedServices("banking")]`): `audit.Record(key, parameters, category)` is saved with the use case, `RecordAndSaveAsync(...)` at once (no other change to save).
10. Security events about an account: `ISecurityEventRecorder.RecordAsync(new SecurityEvent(SecurityEventKeys.KeyRevoked) { … })`. Sign-ins, sign-outs, refused sign-ins, role changes (`IAppUserStore`) and suspended tenants are recorded for you; a feature with keys or consent records its own. IDs only, never what somebody typed.
11. App-specific data (the model of an AI call): `scopes.Current?.Extend("aiModel", model.Name)`; never a framework column, never personal data.
12. Calls of AI clients (MCP) are recorded for you: `audit.mcp.tool-called`, `audit.mcp.tool-refused`, in the module of the tool ([Moderato.AspNetCore.Mcp](../../packages/references/Moderato.AspNetCore.Mcp.Calls.md)).

A module audits through `Moderato.Auditing` and `Moderato.Auditing.EntityFrameworkCore` only; a reference to `Moderato.Modules.Audit*` fails (MOD0502, `ModulesReferenceOnlyContracts()`): the audit module can move to another process.

## Rights (search returns only what the caller may see; no right at all: 403)
|Records|Permission|
|-|-|
|Changes and custom events of a module|`<module>.audit.read-changes`|
|Who viewed what in a module|`<module>.audit.read-views`|
|Security events of the tenant|`identity.audit.read-security`|
|Security events of all tenants, only with `AddAuditModule(a => a.WithPlatformSecurityEvents())`|`identity.audit.read-platform-security`, and no tenant|
|A user's own security events, only with `a.WithOwnSecurityEvents()`|signed in|

A role on a unit shows only the records of that unit and those below it; records without a unit need the right for the whole tenant.

## Wiring (per module)
`modelBuilder`: `HasAuditColumns()` per aggregate and owned child table. `AddMessaging(...).UseEntityFrameworkOutbox<TDbContext>().UseEntityFrameworkAuditing<TDbContext>(audit => audit.Entity<Account>("account", account => account.Id))` (Banking: `UseBankingDatabase()`); every aggregate, checked by `AuditingEvery<Module>Aggregate`. Host: `AddModeratoAuditing()` and `AddAuditModule(a => a.AuditedModules(BankingNames.Module).UseSqlServerConnectionString("Audit", fallbackName: "Default"))`; with the identity module also list `IdentityModule.ModuleName`, else security events are never stored; its migrations (`AuditMigrations.MigrateUp`, package `Moderato.Modules.Audit.Migrations`) run in the app's Migrator.

## Storage
- Records go to the module's outbox in the same transaction → relay → wire contract `<module>.audit-recorded.v1` (`AuditRecordedIntegrationEvent` in `Moderato.Auditing.Primitives`) → central audit module (at least once, stored once by `RecordId`). Broker later, same outbox.
- Indexed on scope/trace, user, system actor, triggered-by user, object, unit, acting-for user, session; queried with `QUERY /api/moderato/audit/records`.
- The audit module has its own schema, DbContext, outbox/inbox and a nullable tenant column (host work has no tenant).

- Append-only: the database refuses a change or removal, as long as the host's identity has data rights only. Never write `UPDATE`/`DELETE` on `audit.AuditRecords`; a correction is a new record.
- A period (partition) per month, made ahead by the app itself; search with a time range, it reads only those months ([Periods](../../packages/references/Moderato.Modules.Audit.md#periods)).

## Privacy and GDPR
- Store user ID, not names; restricted access; configurable retention; per-field value exclusion (`ExcludeValue`).
- Personal-data fields configured per module outside the domain; used by audit, logging, export, anonymisation.
- Forget (anonymise/delete) and export: per project. Export = each module returns a standard tree (sections, items, keys, typed values), bundled to JSON + readable document.
- No personal data or secrets in logs.
