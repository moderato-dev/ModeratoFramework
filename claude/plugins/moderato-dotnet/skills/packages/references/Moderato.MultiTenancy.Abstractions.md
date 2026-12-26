# Moderato.MultiTenancy.Abstractions

For Application and infrastructure of multi-tenant apps: the read-only `ITenantContext` (tenant scope or host scope) and `ITenantCatalog`; `TenantId` comes from [Moderato.MultiTenancy.Primitives](Moderato.MultiTenancy.Primitives.md).

## Install
1. `<ModeratoMultiTenancy>true</ModeratoMultiTenancy>` (`Moderato.Sdk` adds it next to `Moderato.Layer.Application`), or `<PackageReference Include="Moderato.MultiTenancy.Abstractions" />`
2. No registration; the implementation is [Moderato.MultiTenancy](Moderato.MultiTenancy.md).

## Use
```csharp
// Infrastructure (database filter, outbox envelope)
if (tenantContext.IsHostScope) { /* startup, tenant management, cross-tenant administration */ }
var current = tenantContext.RequiredTenantId;          // InvalidOperationException in host scope

// Per-tenant recurring job
var tenants = await catalog.GetAllAsync(cancellationToken);
var tenant = await catalog.FindAsync(tenantId, cancellationToken);   // null = unknown; tenant.Slug, tenant.Name
```

|Type|Meaning|
|-|-|
|`ITenantContext`|`TenantId? TenantId`: the scope's tenant; `null` = host scope|
|`IsHostScope` · `RequiredTenantId`|Extension members on `ITenantContext`|
|`ITenantLinks`|`PathOfAsync(tenantId, path)`, `UriOfAsync(tenantId, appUrl, path)`: a link into a tenant from a mail, push or job; registered by the tenant resolution ([MultiTenancy.AspNetCore](Moderato.MultiTenancy.AspNetCore.md)), so a host that sends mail needs it too|
|`ITenantCatalog`|`GetAllAsync` (ordered by ID), `FindAsync`, `FindBySlugAsync` (also a former slug that still redirects: redirect when `tenant.Slug` differs); asked per request, message and job: answer from memory|
|`TenantInfo(TenantId Id, TenantSlug Slug, string Name)`|A catalog entry; `Status`, `IsSuspended`|

## Behaviour
|Case|Result|
|-|-|
|`TenantId.Parse` of a text such as `acme`|`FormatException`: a slug is not an id|
|`TenantSlug.From("Acme")`, `"-acme"`, `"acme_eu"`, 64 characters, trailing newline|`ArgumentException`|

## Rules
- [Multitenancy](../../dotnet-backend/references/multitenancy.md)
