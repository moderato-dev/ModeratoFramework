# ADR-0024: Context propagation, module names, tenant id

Accepted · backend · 2026-12-11

Amendment decided 2026-12-16: split into multi-tenancy and modularity ADRs (#29)

Amended 2026-12-23: the module name is camelCase, as `ModuleName` always checked; kebab-case only in routes, permissions and the API client (#449)

## Context
- Work crosses hops where the DI scope ends: outbox messages, jobs, outbound calls. Trace, culture, user, tenant and audit scope must survive.
- Module and tenant names end up in schemas, routes, message types, headers and database columns.

## Decision
- `Moderato.Context` carries the context as string headers: `IContextCarrier` per concern (built-in: `traceparent`/`tracestate`, `culture`/`ui-culture`, `user-id`; `tenant-id` from MultiTenancy; `audit-scope-id`/`audit-scope-key` from Auditing), run in registration order by `IContextPropagator.Capture()` and `Restore(headers, scope)` in a new scope. Never tokens, never baggage; a user ID, not a credential.
- Message envelopes and job envelopes carry these headers; the consumer restores them before its handler.
- Module name: one constant in `Domain.Shared` (`<M>Names.Module`), camelCase (`customerCare`, `hrModule`, `oAuth2Clients`; `ModuleName.Pattern`); it is `IModule.Name`, the SQL schema, the key of the module's outbox, idempotency store, jobs and audit policy, and the prefix of its message types and job names (`<module>.<kebab-name>`). Its kebab-case form (`ModuleName.ToKebabCase`: `customer-care`, `hr-module`, `o-auth-2-clients`) is the route prefix (ADR-0044), the first segment of its permissions (ADR-0039) and its folder in the API client.
- Amended by ADR-0064 (#268): the tenant id is a GUID; the DNS label rules below now hold for the slug.
- Tenant id (`TenantId`): a DNS label, 1 to 63 lowercase ASCII letters, digits and inner hyphens: safe in URLs, headers, host names and database names (`varchar(63)` column). Host scope = no tenant (`ITenantContext.TenantId` null).
- The current user lives in `Moderato.AspNetCore.MultiTenancy`, filled from the principal (`sub`/`NameIdentifier`, configurable); `Moderato.Context` stays host-neutral.

## Rejected
|Alternative|Why|
|-|-|
|`AsyncLocal` only|Lost at the outbox and in jobs|
|Forwarding the bearer token|Tokens expire and leak into storage; a user ID suffices|
|Free-form tenant ids (GUID, any text)|Unsafe in hosts, URLs and schema names; case and encoding drift|

## Consequences
- A new concern (e.g. feature flags) adds a carrier, not a field in every message.
- Renaming a module changes its message types, job names and schema: it is a breaking change.
