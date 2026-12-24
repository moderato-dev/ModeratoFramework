# Audit and personal data (ADR-0004)

## Scope
- Always: created/changed by and when, per aggregate (`HasAuditColumns()`).
- Full field history only where the domain needs it. Reads of sensitive data: configurable (`AuditedRead`).

## Audit scopes
1. Scope = business action: key + typed parameters (`audit.accounts.opened`, `{accountName}`); declarative `.Audited(key, lambda)` on the endpoint ([api.md](api.md#audit)) or `IAuditScopeFactory.Begin(...)` in a handler; ambient (AsyncLocal).
2. Changes = children: the `SaveChanges` interceptor diffs registered rows (snapshot) into records.
3. Scope ID, parent ID, OTel trace ID.
4. Sync calls inherit as child scope; events and jobs carry the scope ID.
5. Stored as keys + typed parameters (field names too); translated on read. Every key has a translation (`audit.<area>.<action>`).
6. Level per module/entity (`AddAuditPolicy(module, level, audit => audit.Entity("customer", AuditLevel.Full, c => c.ExcludeValue("name")))`) and per field.
7. Where it came from is filled in for you, over HTTP and in the messages and jobs after it: `application` (the app or a client ID), `channel` (`web`, `api`, `mobile`, `mcp`), unit, acting-for user (AI, impersonation), session. No IP or device: the session has them.
8. App-specific data (the model of an AI call): `scopes.Current?.Extend("aiModel", model.Name)`; never a framework column, never personal data.

## Wiring (per module)
`modelBuilder`: `HasAuditColumns()` per aggregate and owned child table. `AddMessaging(...).UseEntityFrameworkOutbox<TDbContext>().UseEntityFrameworkAuditing<TDbContext>(audit => audit.Entity<Account>("account", account => account.Id))` (Banking: `UseBankingDatabase()`). Host: `AddModeratoAuditing()` and `AddAuditModule(a => a.AuditedModules(BankingNames.Module).UseSqlServerConnectionString("Audit", fallbackName: "Default"))`; its migrations (`AuditMigrations.MigrateUp`, package `Moderato.Modules.Audit.Migrations`) run in the app's Migrator.

## Storage
- Records go to the module's outbox in the same transaction → relay → wire contract `<module>.audit-recorded.v1` (`AuditRecordedIntegrationEvent` in `Moderato.Auditing.Primitives`) → central audit module (at least once, stored once by `RecordId`). Broker later, same outbox.
- Indexed on scope/trace, user, object, unit, acting-for user, session; queried with `QUERY /api/moderato/audit/records` (permission `audit.records.read`).
- The audit module has its own schema, DbContext, outbox/inbox and a nullable tenant column (host work has no tenant).

## Privacy and GDPR
- Store user ID, not names; restricted access; configurable retention; per-field value exclusion (`ExcludeValue`).
- Personal-data fields configured per module outside the domain; used by audit, logging, export, anonymisation.
- Forget (anonymise/delete) and export: per project. Export = each module returns a standard tree (sections, items, keys, typed values), bundled to JSON + readable document.
- No personal data or secrets in logs.
