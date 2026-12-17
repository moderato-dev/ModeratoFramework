# Multitenancy

- Tenant management is its own module. Other domains (and the application layer) never see tenants.
- Strategy per project; the framework implements the **tenant column**: tenant id = DNS label (`TenantId`, 1–63 lowercase letters, digits, inner hyphens). Tenants come from `ITenantCatalog` (`Moderato:MultiTenancy:Tenants` in configuration, or the tenant module's catalog). Opt-in: `<ModeratoMultiTenancy>true</ModeratoMultiTenancy>` in `Directory.Build.props` (the app template sets it) adds the multitenancy packages next to the layer packages; `TenantId` (`Moderato.MultiTenancy.Primitives`, `TenantId.Create`/`TryParse`/`From`) may travel in `Domain.Shared`, contracts and messages (ADR-0042).
- Request: `UseModeratoCurrentUser()` + `UseModeratoTenantResolution()` (claim `tenant_id` by default, or an `ITenantResolver`) fill the scoped `ITenantContext`; no tenant → 403 `tenancy.tenant-required`, unknown → 403 `tenancy.tenant-unknown`. A client-chosen tenant (URL, header) answers 404 and the resolver checks membership.
- Database: every tenant-owned row type calls `IsTenantOwned()` (`TenantId` column, query filter, save guard); the DbContext implements `ITenantIsolatedDbContext` and is registered with `.UseTenantIsolation()`. Fail-closed: a query on tenant-owned rows in host scope throws; `IgnoreQueryFilters()` is refused. Another tenant's row simply does not exist → 404.
- Host-scope maintenance only: `using (db.TenantIsolation.BypassForHostMaintenance("reason"))` (greppable, reason required, not nested). Prefer a scope per tenant (`TenantContextAccessor.Set`). Raw SQL is not filtered: add the tenant predicate yourself.
- Not tenant-isolated on purpose: the audit module (own nullable tenant column: host work has none; it checks the tenant on write and filters on read), outbox and inbox rows (relay runs in host scope), idempotency records (scoped by tenant in their key).

|Crossing|Tenant handling|
|-|-|
|HTTP|Resolved from the token (claim) or the strategy|
|Domain events|None (same module, same tenant)|
|Integration events|`tenant-id` header in the envelope, restored in the subscriber's scope|
|Background jobs|Captured on schedule, restored on execute; `RecurringScope.PerTenant` runs once per catalog tenant|
|Webhooks|`SkipTenantResolution()` + `TenantSelection.TrySelectAsync(payload tenant)`|

Exception: tenant management and cross-tenant administration: there the tenant is the domain. Tests: `api.Teller(tenant)`, `api.InTenantAsync(tenant, …)`; each tenant scenario asserts 404 for another tenant's data.
