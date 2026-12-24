# Moderato.Modules.Tenants.Contracts

For the app's own code and clients of the tenant module ([Moderato.Modules.Tenants](Moderato.Modules.Tenants.md)): `ITenants`, the requests, the response, the errors and the permissions.

## Install
1. `<PackageReference Include="Moderato.Modules.Tenants.Contracts" />` in the `Application` project that creates tenants; arrives in the host with the module.
2. Nothing to register: `AddTenantsModule` registers `ITenants`.

## Use
```csharp
// (src/dotnet/Modules/Tenants/Moderato.Modules.Tenants.Tests/CreatingATenant.cs)
var created = await tenants.CreateAsync(
    new NewTenant(TenantSlug.From("acme"), "Acme"),
    cancellationToken);   // Result<TenantResponse, CreateTenantError>
```

|Type|Meaning|
|-|-|
|`ITenants.CreateAsync(NewTenant)`|The use case behind `POST`; checks no permission: the caller decides who may call it, but a system actor (a message or job) gets an `InvalidOperationException` (ADR-0068)|
|`NewTenant(Slug, Name)` · `Id`|The new tenant · an ID it has already (moved from configuration, demo data)|
|`CreateTenantError`|`InvalidTenantNameError`, `TenantExistsError`, `TenantSlugTakenError`|
|`CreateTenantRequest` · `RenameTenantRequest` · `TenantResponse` · `FormerSlugItem`|Bodies of the endpoints; `FreeFrom` empty = held until released|
|`TenantsPermissions`|`tenants.read`, `.create`, `.rename`, `.suspend`, `.resume`, `.release-slug`; `All` for a platform role|

## Rules
- [Multi-tenancy](../../dotnet-backend/references/multitenancy.md)
