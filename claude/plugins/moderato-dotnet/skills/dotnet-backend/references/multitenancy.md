# Multitenancy

- Tenant management is its own module: [Moderato.Modules.Tenants](../../packages/references/Moderato.Modules.Tenants.md) (create, rename, suspend at runtime; the app chooses what happens to an old slug). App code creates a tenant through `ITenants`, never in the tables. Other domains (and the application layer) never see tenants.
- Strategy per project; the framework implements the **tenant column**: `TenantId` = a time-ordered GUID that never changes: the only key in tables, headers, messages and jobs. `TenantSlug` = the readable name (`acme`, DNS label) for people, URLs and logs; never store it as the key, a rename would touch every row (ADR-0064). Tenants (id, slug, name) come from `ITenantCatalog` (`Moderato:MultiTenancy:Tenants` in configuration, or the tenant module's database). Opt-in: `<ModeratoMultiTenancy>true</ModeratoMultiTenancy>` in `Directory.Build.props` (the app template sets it) adds the multitenancy packages next to the layer packages; `TenantId` (`Moderato.MultiTenancy.Primitives`) may travel in `Domain.Shared`, contracts and messages (ADR-0042).
- Request: `UseModeratoCurrentUser()` + `UseModeratoTenantResolution()` (claim `tenant_id` by default, or an `ITenantResolver`) fill the scoped `ITenantContext`; the claim holds the GUID; no tenant → 403 `tenancy.tenant-required`, unknown → 403 `tenancy.tenant-unknown`, suspended → 403 `tenancy.tenant-suspended`. A client-chosen tenant (URL, header) answers 404 and the resolver checks membership.
- Database: every tenant-owned row type calls `IsTenantOwned()` (`TenantId` column, query filter, save guard); the DbContext implements `ITenantIsolatedDbContext` and is registered with `.UseTenantIsolation()`. Fail-closed: a query on tenant-owned rows in host scope throws; `IgnoreQueryFilters()` is refused. Another tenant's row simply does not exist → 404.
- Host-scope maintenance only: `using (db.TenantIsolation.BypassForHostMaintenance("reason"))` (greppable, reason required, not nested). Prefer a scope per tenant (`TenantContextAccessor.Set`). Raw SQL is not filtered: add the tenant predicate yourself.
- Not tenant-isolated on purpose: the audit module (own nullable tenant column: host work has none; it checks the tenant on write and filters on read), outbox and inbox rows (relay runs in host scope), idempotency records (scoped by tenant in their key).
- Suspended tenant (`TenantInfo.IsSuspended`): sessions and tokens are refused, sign-in shows a message page, jobs and outgoing messages wait without losing an attempt. The framework does this; do not check it in app code. A webhook gets `false` from `TrySelectAsync`.

|Crossing|Tenant handling|
|-|-|
|HTTP|Resolved from the token (claim) or the strategy|
|Domain events|None (same module, same tenant)|
|Integration events|`tenant-id` header in the envelope, restored in the subscriber's scope|
|Background jobs|Captured on schedule, restored on execute; `RecurringScope.PerTenant` runs once per catalog tenant|
|Webhooks|`SkipTenantResolution()` + `TenantSelection.TrySelectAsync(payload tenant)`|

Logs: every line of a request, message or job in a tenant carries `TenantId` and `TenantSlug` (log scope); do not add them by hand.

Exception: tenant management and cross-tenant administration: there the tenant is the domain. Tests: `api.Teller(tenant)`, `api.InTenantAsync(tenant, …)`; each tenant scenario asserts 404 for another tenant's data.
