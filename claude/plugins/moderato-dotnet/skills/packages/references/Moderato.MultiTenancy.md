# Moderato.MultiTenancy

Host-neutral multi-tenancy: the scoped, settable tenant context, the `tenant-id` context carrier and a configuration-backed `ITenantCatalog`. The ASP.NET Core adapter resolves the tenant of a request; this package carries it through messages and jobs.

## Install
1. `<PackageReference Include="Moderato.MultiTenancy" />`
2. Host: `services.AddModeratoMultiTenancy(builder.Configuration)` (tenants from configuration), or `services.AddModeratoMultiTenancy()` plus the `ITenantCatalog` of a tenant management module.

## Use
```csharp
// Edge (HTTP adapter, job runner): once per scope
scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.From("acme"));

// Infrastructure reads it
var tenantId = scope.ServiceProvider.GetRequiredService<ITenantContext>().TenantId;   // null = host scope

// Messages and jobs: IContextPropagator captures and restores it (header tenant-id)
```

```json
{
  "Moderato": {
    "MultiTenancy": {
      "Tenants": [ { "Id": "acme", "Name": "Acme" }, { "Id": "globex", "Name": "Globex" } ]
    }
  }
}
```

|Registration|Lifetime|
|-|-|
|`TenantContextAccessor`, `ITenantContext` (same instance)|Scoped|
|Tenant carrier (after trace, culture, user; calls `AddModeratoContext`)|Scoped|
|`ITenantCatalog` from `MultiTenancyOptions` (overload with configuration only)|Singleton|

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`Moderato:MultiTenancy:Tenants`|—|At least one tenant; validated on start|
|`…:Tenants:n:Id`|—|Required, `TenantId.Pattern`, unique|
|`…:Tenants:n:Name`|—|Required display name|

## Behaviour
|Case|Result|
|-|-|
|Scope without `Set`|Host scope|
|`Set` with the same tenant again|Allowed|
|`Set` with another tenant, or `default`|`InvalidOperationException` / `ArgumentException`: one tenant per scope; create a scope per tenant|
|Captured in host scope|No `tenant-id` header; restored scope stays in host scope|
|Invalid `tenant-id` header|`FormatException` on restore|
|Invalid, missing or duplicate configured tenant|`OptionsValidationException` on start (`ValidateOnStart`), message names the setting|

Scoped, not `AsyncLocal`: every path that needs a tenant (request, message, job) runs in its own DI scope.

## Rules
- [Multitenancy](../../dotnet-backend/references/multitenancy.md)
- Domain code never sees tenants; other tenant's data → 404.
