# Moderato.MultiTenancy.Abstractions

`TenantId`, the read-only `ITenantContext` (tenant scope or host scope) and `ITenantCatalog`. BCL only. For infrastructure and edges: domain and application code never see tenants.

## Install
1. `<PackageReference Include="Moderato.MultiTenancy.Abstractions" />` (or via `Moderato.Layer.Application`)
2. No registration; the implementation is [Moderato.MultiTenancy](Moderato.MultiTenancy.md).

## Use
```csharp
var acme = new TenantId("acme");                      // ArgumentException when invalid
TenantId.TryParse("acme", null, out var tenantId);    // header, route value

// Infrastructure (database filter, outbox envelope)
if (tenantContext.IsHostScope) { /* startup, tenant management, cross-tenant administration */ }
var current = tenantContext.RequiredTenantId;          // InvalidOperationException in host scope

// Per-tenant recurring job
var tenants = await catalog.GetAllAsync(cancellationToken);
var tenant = await catalog.FindAsync(new TenantId("acme"), cancellationToken);   // null = unknown
```

|Type|Meaning|
|-|-|
|`TenantId`|`readonly record struct`; `string Value`; `ISpanParsable`; formats as the value; `default` formats as empty|
|`TenantId.Pattern`|DNS label: 1 to 63 lowercase ASCII letters, digits and inner hyphens; safe in URLs, headers, host and database names|
|`ITenantContext`|`TenantId? TenantId`: the scope's tenant; `null` = host scope|
|`IsHostScope` · `RequiredTenantId`|Extension members on `ITenantContext`|
|`ITenantCatalog`|`GetAllAsync` (ordered by ID), `FindAsync`|
|`TenantInfo(TenantId Id, string Name)`|A catalog entry|

## Behaviour
|Case|Result|
|-|-|
|`new TenantId("Acme")`, `"-acme"`, `"acme_eu"`, 64 characters, trailing newline|`ArgumentException`|
|`TenantId.Parse` of an invalid value|`FormatException`|
|GUID as tenant ID|Valid in lowercase `D` format|

## Rules
- [Multitenancy](../../dotnet-backend/references/multitenancy.md)
