# Moderato.Modules.Tenants.Contracts

For the app's own code and clients of the tenant module ([Moderato.Modules.Tenants](Moderato.Modules.Tenants.md)): `ITenantCreator`, the requests, the response, the errors and the permissions.

## Install
1. `<PackageReference Include="Moderato.Modules.Tenants.Contracts" />` in the `Application` project that creates tenants; arrives in the host with the module.
2. Nothing to register: `AddTenantsModule` registers `ITenantCreator`.

## Use
```csharp
// (src/dotnet/Modules/Tenants/Moderato.Modules.Tenants.Tests/CreatingATenant.cs)
var created = await tenantCreator.CreateAsync(
    new NewTenant(TenantSlug.From("acme"), "Acme"),
    cancellationToken);   // Result<TenantResponse, CreateTenantError>

// With what belongs to it, all or nothing (samples/Ticketing/src/Ticketing.Host/SigningUp/SignUpOrganisationHandler.cs)
var signedUp = await tenantCreator.CreateAsync<SignUpError>(
    new NewTenant(request.Slug, request.OrganisationName),
    toError: error => error,                                                      // CreateTenantError → the app's union
    setUp: (services, token) => AddHallAndAdminAsync(services, request, token),   // Result<SignUpError>; in the new tenant
    cancellationToken);
```

|Type|Meaning|
|-|-|
|`ITenantCreator.CreateAsync(NewTenant)`|The use case behind `POST`; checks no permission: the caller decides who may call it, but a system actor (a message or job) gets an `InvalidOperationException` (ADR-0068)|
|`ITenantCreator.CreateAsync<TError>(…, toError, setUp)`|The tenant and `setUp` in one transaction: an error or exception leaves nothing behind. `services` = a scope in the new tenant (handlers, `ITenantAdmins`, `UserManager`). Every module it writes to has the connection string of the tenant module; no mail or call to another system inside; it can run again after a database retry|
|`NewTenant(Slug, Name)` · `Id`|The new tenant · an ID it has already (moved from configuration, demo data)|
|`CreateTenantError`|`InvalidTenantNameError`, `TenantExistsError`, `TenantSlugTakenError`|
|`CreateTenantRequest` · `RenameTenantRequest` · `TenantResponse` · `FormerSlugItem`|Bodies of the endpoints; `FreeFrom` empty = held until released|
|`TenantProfileResponse` · `ChangeTenantProfileRequest`|Name and contact of the own tenant (`GET`/`PUT /current`); the slug is not in it|
|`TenantsQuery` · `TenantListItem`|The list: `Search`, `IsSuspended`, page · one tenant in it|
|`TenantsPermissions`|`tenants.read`, `.create`, `.rename`, `.suspend`, `.resume`, `.release-slug`, `.users.read`, `.users.disable`, `.users.enable`; `.profile.read` and `.profile.edit` for a tenant admin (own tenant); `Platform` for a platform role, `All` = what the module registers|

## Rules
- [Multi-tenancy](../../dotnet-backend/references/multitenancy.md)
