# Moderato.Modules.Tenants

The tenant module (ADR-0064): tenants in the database, created, renamed and suspended while the app runs. Optional: without it the tenants come from configuration ([Moderato.MultiTenancy](Moderato.MultiTenancy.md)).

## Install
A new app: `dotnet new moderato-app … --tenant-catalog database` does all of this. An existing one:
1. `<PackageReference Include="Moderato.Modules.Tenants" />` in every host, the worker too: jobs and messages of a suspended tenant wait there.
2. `builder.AddTenantsModule(...)`; its catalog replaces the configured one, before or after `AddModeratoMultiTenancy`. `Moderato:MultiTenancy:Tenants` is then not read: delete it.
3. Migration: `.AddTenants()` in the app's Migrator ([Moderato.Modules.Tenants.Migrations](Moderato.Modules.Tenants.Migrations.md)).
4. Audit: add `TenantsModule.ModuleName` to `AuditedModules(...)` ([Moderato.Modules.Audit](Moderato.Modules.Audit.md)).
5. Give the permissions of [Moderato.Modules.Tenants.Contracts](Moderato.Modules.Tenants.Contracts.md) to platform roles: `TenantsPermissions.Platform` in a `PlatformRole` with `RoleLevels.App`; the tenant admin role only `ProfileRead` and `ProfileEdit` (the own organisation); the platform role gets neither (it has no tenant of its own).
6. Screens: npm package `@moderato-dev/module-tenants` ([below](#screens)).

## Use
```csharp
// Host (src/dotnet/Modules/Tenants/Moderato.Modules.Tenants.Tests/Fixtures/TenantsApp.cs)
builder.AddTenantsModule(tenants => tenants
    .UseSqlServerConnectionString("Tenants", fallbackName: "Default")
    .CreatedByPlatformAdmins()
    .FreeOldSlugsAfter(TimeSpan.FromDays(90)));   // or ReserveOldSlugs(), FreeOldSlugsAtOnce()

```
From the app's own code, alone or with a first admin and own data: `ITenantCreator` ([Contracts](Moderato.Modules.Tenants.Contracts.md)).

|Endpoint (`/api/moderato/tenants`)|Permission|Result|
|-|-|-|
|`QUERY /`|`tenants.read`|200 `PagedResult<TenantListItem>`, by name; `search` in name and slug, `isSuspended`|
|`GET /{tenantId}`|`tenants.read`|200 `TenantResponse` + `ETag`; 404|
|`POST /`|`tenants.create`|201; 409 `tenants.slug-taken`, also for a repeated submit. Optional `firstAdminEmail` names the first tenant admin ([rules](Moderato.Modules.Identity.md#manage-roles-in-the-app)); 422 `tenants.first-admin-not-supported` without `ManageRoles`|
|`PUT /{tenantId}` with `If-Match`|`tenants.rename`|200; name and slug; 409 `tenants.slug-taken`, 412|
|`POST /{tenantId}/suspend` · `/resume`|`tenants.suspend` · `tenants.resume`|200; twice = no change|
|`DELETE /slugs/{slug}`|`tenants.release-slug`|204; 422 `tenants.slug-in-use` for a current slug, 404 `tenants.slug-not-found`|
|`QUERY /{tenantId}/users`|`tenants.users.read`|200 `PagedResult<UserListItem>`: the users of that tenant, also of a suspended one; 422 `tenants.users-not-supported` without the identity module's `UseUsersPerTenant()`|
|`POST /{tenantId}/users/{userId}/disable` · `/enable`|`tenants.users.disable` · `.enable`|204; 422 `identity.last-tenant-admin` (with `ManageRoles`)|

|`GET /current`|`tenants.profile.read`|200 `TenantProfileResponse` (name, contact name, contact email) + `ETag`: the tenant of the request, in tenant scope; never another one; 403 `tenancy.tenant-required` without a tenant (platform request)|
|`PUT /current` with `If-Match`|`tenants.profile.edit`|200; name and contact; the slug stays (only the platform renames); 400 `tenants.contact-invalid`, 412|

No endpoint lists the users of all tenants, and the rest of a tenant's data stays closed for the platform.

## Screens
`@moderato-dev/module-tenants` (en, nl, fr, de), for users without a tenant who have `tenants.read`; example `samples/Ticketing/src/web/app/src/`.

|Export|Where|
|-|-|
|`tenantsFeature`, `tenantsMessages`|`features` and `featureMessages`: `/tenants` (list, search, status) and `/tenants/<id>` (its users: search, status, last sign-in, block and unblock), menu entry included|
|`<TenantChooser>{start page}</TenantChooser>`|The route `/`: the platform administrator chooses a tenant, everybody else sees the start page|
|`<TenantSwitcher />`|The layout: to another tenant without signing out; nothing for others|
|`organisationSettingsSection`|`tenantSettings([organisationSettingsSection, …])`: name and contact of the own organisation at `/settings/organisation`; read-only without `tenants.profile.edit`|
|`useIsPlatformAdmin()`|Own screens|

- Choosing a tenant opens its management page, never its data. Without `tenants.users.read` the screens do not mention users: leave it out of the role in an app that keeps no users.
- Not yet: a switcher for users with several tenants (one sign-on, #246); create, rename and suspend have endpoints, no screens.
- The first platform administrator: a stored app user without a tenant that has the platform role (`IAppUserStore.CreateAsync` in host scope; `samples/Ticketing/src/Ticketing.Host/Seeding/PlatformAdmin.cs`), or a role from the identity provider. Local accounts: `.AddFirstAdmin("platform", hasUsersPerTenant: true)` in the Migrator ([Moderato.Modules.Identity](Moderato.Modules.Identity.md)).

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
|Audit|Every action has its scope: `audit.tenants.created`, `.renamed`, `.suspended`, `.resumed`, `.slug-released`, `.user-disabled`, `.user-enabled`; entities `tenant`, `tenant-slug`. With the identity module a suspension and its end are also security events, in the tenant itself|

## Rules
- [Multi-tenancy](../../dotnet-backend/references/multitenancy.md)
