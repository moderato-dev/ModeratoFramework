# Moderato.MultiTenancy

Host-neutral multi-tenancy: the scoped, settable tenant context, the `tenant-id` context carrier and a configuration-backed `ITenantCatalog`. The ASP.NET Core adapter resolves the tenant of a request; this package carries it through messages and jobs.

## Install
1. `<PackageReference Include="Moderato.MultiTenancy" />`
2. Host: `services.AddModeratoMultiTenancy(builder.Configuration)` (tenants from configuration), or `services.AddModeratoMultiTenancy()` plus [Moderato.Modules.Tenants](Moderato.Modules.Tenants.md) (tenants in the database) or an own `ITenantCatalog`.

## Use
```csharp
// Edge (HTTP adapter, job runner): once per scope
scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenant);   // TenantInfo of the catalog, or a TenantId

// Infrastructure reads it
var tenantId = scope.ServiceProvider.GetRequiredService<ITenantContext>().TenantId;   // null = host scope

// Messages and jobs: IContextPropagator captures and restores it (header tenant-id)
```

```json
{
  "Moderato": {
    "MultiTenancy": {
      "Tenants": [
        { "Id": "0193f000-0000-7000-8000-00000000000a", "Slug": "acme", "Name": "Acme" },
        { "Id": "0193f000-0000-7000-8000-00000000000b", "Slug": "globex", "Name": "Globex" }
      ]
    }
  }
}
```

|Registration|Lifetime|
|-|-|
|`TenantContextAccessor`, `ITenantContext` (same instance)|Scoped|
|Tenant carrier (after trace, culture, user; calls `AddModeratoContext`)|Scoped|
|`ITenantCatalog` from `MultiTenancyOptions` (overload with configuration only)|Singleton|
|Gate for suspended tenants (`IContextGate`): their jobs and outgoing messages wait|Scoped|

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`Moderato:MultiTenancy:Tenants`|—|At least one tenant; validated on start|
|`…:Tenants:n:Id`|—|Required GUID, unique, never changes; make it time-ordered (`Guid.CreateVersion7()`)|
|`…:Tenants:n:Slug`|—|Required, `TenantSlug.Pattern`, unique|
|`…:Tenants:n:Name`|—|Required display name|

## Behaviour
|Case|Result|
|-|-|
|Scope without `Set`|Host scope|
|`Set` with the same tenant again|Allowed|
|`Set` with another tenant, or `default`|`InvalidOperationException` / `ArgumentException`: one tenant per scope; create a scope per tenant|
|Captured in host scope|No `tenant-id` header; restored scope stays in host scope|
|Invalid `tenant-id` header (not a GUID)|`FormatException` on restore|
|Log lines of a request, message or job in a tenant|Scope values `TenantId` and `TenantSlug` (slug from the catalog; unknown tenant: id only)|
|Invalid, missing or duplicate id or slug|`OptionsValidationException` on start (`ValidateOnStart`), message names the setting|
|Another `ITenantCatalog` replaces the configured one|`Moderato:MultiTenancy:Tenants` is neither read nor validated|

Scoped, not `AsyncLocal`: every path that needs a tenant (request, message, job) runs in its own DI scope.

## Rules
- [Multitenancy](../../dotnet-backend/references/multitenancy.md)
- Domain code never sees tenants; other tenant's data → 404.
