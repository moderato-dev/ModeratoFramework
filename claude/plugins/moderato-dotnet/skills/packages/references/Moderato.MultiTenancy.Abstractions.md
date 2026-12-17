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
var tenant = await catalog.FindAsync(TenantId.From("acme"), cancellationToken);   // null = unknown
```

|Type|Meaning|
|-|-|
|`ITenantContext`|`TenantId? TenantId`: the scope's tenant; `null` = host scope|
|`IsHostScope` · `RequiredTenantId`|Extension members on `ITenantContext`|
|`ITenantCatalog`|`GetAllAsync` (ordered by ID), `FindAsync`|
|`TenantInfo(TenantId Id, string Name)`|A catalog entry|

## Behaviour
|Case|Result|
|-|-|
|`TenantId.From("Acme")`, `"-acme"`, `"acme_eu"`, 64 characters, trailing newline|`ArgumentException`|
|`TenantId.Parse` of an invalid value|`FormatException`|
|GUID as tenant ID|Valid in lowercase `D` format|

## Rules
- [Multitenancy](../../dotnet-backend/references/multitenancy.md)
