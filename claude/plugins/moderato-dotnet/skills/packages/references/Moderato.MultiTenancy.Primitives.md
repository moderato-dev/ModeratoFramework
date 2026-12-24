# Moderato.MultiTenancy.Primitives

For Domain.Shared, contracts and messages of multi-tenant apps: `TenantId` (the key, a time-ordered GUID) and `TenantSlug` (the readable name), generated values (level 0, ADR-0042, ADR-0064). Apps without multitenancy never reference it.

## Install
1. `<ModeratoMultiTenancy>true</ModeratoMultiTenancy>` in the app's `Directory.Build.props`: `Moderato.Sdk` adds it next to `Moderato.Layer.Domain.Shared`, `.Domain` and `.Contracts` ([Moderato.Sdk](Moderato.Sdk.md)). Or `<PackageReference Include="Moderato.MultiTenancy.Primitives" />`.
2. No registration: `AddModeratoMultiTenancy` ([Moderato.MultiTenancy](Moderato.MultiTenancy.md)) adds `MultiTenancyStronglyTypedValues.Catalog` (OpenAPI schema, EF Core converter).

## Use
```csharp
TenantId.TryParse(header, null, out var tenantId);    // claim, header, message: the GUID
var id = TenantId.New(timeProvider);                  // a new tenant
var slug = TenantSlug.Create(input);                  // Result<TenantSlug, InvalidTenantSlugError>
var acme = TenantSlug.From("acme");                   // trusted (storage, tests)
```

|Type|Meaning|
|-|-|
|`TenantId`|`[StronglyTypedId(GuidKind.V7)]`: on every tenant-owned row, in headers, messages and jobs; never changes|
|`TenantSlug`|`[ValueObject<string>]`: `Value`, `Create`, `TryCreate`, `From`, `IParsable`, `[JsonConverter]` (invalid JSON value → 400); for people, URLs and logs, never a key|
|`TenantSlug.Pattern`|DNS label: 1 to 63 lowercase ASCII letters, digits and inner hyphens; safe in URLs, headers, host and database names|
|`TenantStatus`|`Active`, `Suspended`|
|`InvalidTenantSlugError : InvalidError`|Code `tenancy.tenant-slug-invalid`|
|`MultiTenancyStronglyTypedValues.Catalog`|The package's catalog (`TenantId`, `TenantSlug`)|

## Rules
- Only `TenantId` travels and is stored: a rename then touches no table (ADR-0064). `TenantSlug` is looked up in the catalog; `ITenantContext` and `ITenantCatalog` stay in [Moderato.MultiTenancy.Abstractions](Moderato.MultiTenancy.Abstractions.md).
- [Multi-tenancy](../../dotnet-backend/references/multitenancy.md)
