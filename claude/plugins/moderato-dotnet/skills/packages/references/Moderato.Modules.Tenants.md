# Moderato.Modules.Tenants

The tenant module (ADR-0064): tenants in the database, created, renamed and suspended while the app runs. Optional: without it the tenants come from configuration ([Moderato.MultiTenancy](Moderato.MultiTenancy.md)).

## Install
1. `<PackageReference Include="Moderato.Modules.Tenants" />` in every host, the worker too: jobs and messages of a suspended tenant wait there.
2. `builder.AddTenantsModule(...)`; its catalog replaces the configured one, before or after `AddModeratoMultiTenancy`. `Moderato:MultiTenancy:Tenants` is then not read: delete it.
3. Migration: `.AddTenants()` in the app's Migrator ([Moderato.Modules.Tenants.Migrations](Moderato.Modules.Tenants.Migrations.md)).
4. Audit: add `TenantsModule.ModuleName` to `AuditedModules(...)` ([Moderato.Modules.Audit](Moderato.Modules.Audit.md)).
5. Give the permissions of [Moderato.Modules.Tenants.Contracts](Moderato.Modules.Tenants.Contracts.md) to platform roles only.

## Use
```csharp
// Host (src/dotnet/Modules/Tenants/Moderato.Modules.Tenants.Tests/Fixtures/TenantsApp.cs)
builder.AddTenantsModule(tenants => tenants
    .UseSqlServerConnectionString("Tenants", fallbackName: "Default")
    .CreatedByPlatformAdmins()
    .FreeOldSlugsAfter(TimeSpan.FromDays(90)));   // or ReserveOldSlugs(), FreeOldSlugsAtOnce()

```
From the app's own code, alone or with a first admin and own data: `ITenants` ([Contracts](Moderato.Modules.Tenants.Contracts.md)).

|Endpoint (`/api/moderato/tenants`)|Permission|Result|
|-|-|-|
|`GET /{tenantId}`|`tenants.read`|200 `TenantResponse` + `ETag`; 404|
|`POST /`|`tenants.create`|201; 409 `tenants.slug-taken`, also for a repeated submit. Optional `firstAdminEmail` names the first tenant admin ([rules](Moderato.Modules.Identity.md#manage-roles-in-the-app)); 422 `tenants.first-admin-not-supported` without `ManageRoles`|
|`PUT /{tenantId}` with `If-Match`|`tenants.rename`|200; name and slug; 409 `tenants.slug-taken`, 412|
|`POST /{tenantId}/suspend` · `/resume`|`tenants.suspend` · `tenants.resume`|200; twice = no change|
|`DELETE /slugs/{slug}`|`tenants.release-slug`|204; 422 `tenants.slug-in-use` for a current slug, 404 `tenants.slug-not-found`|

## Configure
No defaults: `AddTenantsModule` throws `InvalidOperationException` until every choice is made.

|Choice|Options|
|-|-|
|Database|`UseSqlServer(connectionString)` · `UseSqlServerConnectionString(name, fallbackName?)`; schema `tenants`|
|Who creates tenants|`CreatedByPlatformAdmins()`|
|Old slug after a rename|`ReserveOldSlugs()`: redirects, free only when released · `FreeOldSlugsAfter(period)`: redirects for the period, then another tenant can take it · `FreeOldSlugsAtOnce()`: free, no redirect|

## Behaviour
|Case|Result|
|-|-|
|Caller with a tenant|403 `tenancy.platform-user-required`, whatever the permissions|
|Old slug|`ITenantCatalog.FindBySlugAsync(old)` returns the tenant with its current slug: redirect when they differ|
|Rename back to an own former slug|Allowed, with every policy|
|Another policy later|Slugs that were given up before keep the date they got|
|Released slug|No longer redirects, anyone can claim it|
|Suspended tenant|Requests 403 `tenancy.tenant-suspended`, also with a valid token; sessions end; sign-in ends on `/bff/tenant-suspended`; jobs and outgoing messages wait and go on within a minute after `resume`; the data stays|
|Already running at that moment|A running job and a message that was already sent are finished|
|Change seen by the other instances|Within a second (cache: at most one query per tenant per second and instance); on the instance that made it at once|
|Audit|Every action has its scope: `audit.tenants.created`, `.renamed`, `.suspended`, `.resumed`, `.slug-released`; entities `tenant`, `tenant-slug`. With the identity module a suspension and its end are also security events, in the tenant itself|

## Rules
- [Multi-tenancy](../../dotnet-backend/references/multitenancy.md)
