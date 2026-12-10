# Audit and personal data (ADR-0004)

## Scope
- Always: created/changed by and when, per aggregate.
- Full field history only where the domain needs it. Reads of sensitive data: configurable.

## Audit scopes
1. Scope = business action: key + typed parameters (`audit.accounts.opened`, `{accountName}`); `.Audited(...)` on the endpoint or explicit in a handler; ambient (AsyncLocal).
2. Changes = children: repository snapshot diff + domain event meaning.
3. Scope ID, parent ID, OTel trace ID.
4. Sync calls inherit as child scope; events and jobs carry the scope ID.
5. Stored as keys + typed parameters (field names too); translated on read.
6. Level per module/entity (off, basic, full, reads) and per field.

## Storage
- Module outbox, same transaction → relay → central audit module (at least once, idempotent). Broker later, same outbox.
- Indexed on scope/trace, user, object; queried via the audit module's contracts.

## Privacy and GDPR
- Store user ID, not names; restricted access; configurable retention; per-field value exclusion.
- Personal-data fields configured per module outside the domain (attribute optional); used by audit, logging, export, anonymisation.
- Forget (anonymise/delete) and export: per project. Export = each module returns a standard tree (sections, items, keys, typed values), default from configured fields, overridable; bundled to JSON + readable document.
- No personal data or secrets in logs.
