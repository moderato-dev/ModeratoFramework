# Moderato.MultiTenancy.Primitives

For Domain.Shared, contracts and messages of multi-tenant apps: `TenantId`, a generated value object (level 0, ADR-0042). Apps without multitenancy never reference it.

## Install
1. `<ModeratoMultiTenancy>true</ModeratoMultiTenancy>` in the app's `Directory.Build.props`: `Moderato.Sdk` adds it next to `Moderato.Layer.Domain.Shared`, `.Domain` and `.Contracts` ([Moderato.Sdk](Moderato.Sdk.md)). Or `<PackageReference Include="Moderato.MultiTenancy.Primitives" />`.
2. No registration: `AddModeratoMultiTenancy` ([Moderato.MultiTenancy](Moderato.MultiTenancy.md)) adds `MultiTenancyStronglyTypedValues.Catalog` (OpenAPI schema, EF Core converter).

## Use
```csharp
var created = TenantId.Create(input);                 // Result<TenantId, InvalidTenantIdError>
TenantId.TryParse("acme", null, out var tenantId);    // header, route value
var acme = TenantId.From("acme");                     // trusted (storage, tests): no validation
```

|Type|Meaning|
|-|-|
|`TenantId`|`[ValueObject<string>]`: `Value`, `Create`, `TryCreate`, `From`, `IParsable`/`ISpanParsable`, `[JsonConverter]` (invalid JSON value → 400); formats as the value, `default` as empty|
|`TenantId.Pattern`|DNS label: 1 to 63 lowercase ASCII letters, digits and inner hyphens; safe in URLs, headers, host and database names|
|`InvalidTenantIdError : InvalidError`|Code `tenancy.tenant-id-invalid`|
|`MultiTenancyStronglyTypedValues.Catalog`|The package's catalog (`TenantId`)|

## Rules
- Only `TenantId` travels; `ITenantContext` and `ITenantCatalog` stay in [Moderato.MultiTenancy.Abstractions](Moderato.MultiTenancy.Abstractions.md).
- [Multi-tenancy](../../dotnet-backend/references/multitenancy.md)
