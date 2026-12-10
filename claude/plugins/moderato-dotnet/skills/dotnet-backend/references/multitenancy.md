# Multitenancy

- Tenant management is its own module. Other domains (and the application layer) don't know about tenants.
- API resolves the tenant (URL/header/... per strategy) into a scoped tenant context; the database layer filters (db per tenant or tenant column). Strategy per project.
- Other tenant's data → 404.

|Crossing|Tenant handling|
|-|-|
|HTTP|URL or header, per strategy|
|Domain events|None (same module, same tenant)|
|Integration events|Tenant ID in the envelope (infrastructure)|
|Background jobs|Job wrapper stores it on schedule, restores it on execute|

Exception: tenant management and cross-tenant administration (e.g. per-tenant DNS check job) — there the tenant is the domain.
