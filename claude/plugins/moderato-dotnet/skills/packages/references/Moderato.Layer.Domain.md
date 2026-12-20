# Moderato.Layer.Domain

For `<M>.Domain`: the [Moderato.Layer.Domain.Shared](Moderato.Layer.Domain.Shared.md) set plus `Moderato.Domain` (aggregates, domain events) in one reference.

## Install
1. `<PackageReference Include="Moderato.Layer.Domain" />` in `<M>.Domain`.
2. Not in `<M>.Domain.Shared`: it brings `Moderato.Domain` (MOD0504); use `Moderato.Layer.Domain.Shared` there.
3. Multi-tenant apps: `<ModeratoMultiTenancy>true</ModeratoMultiTenancy>` adds `Moderato.MultiTenancy.Primitives` ([Moderato.Sdk](Moderato.Sdk.md)).

## Use
```xml
<!-- Banking.Domain.csproj -->
<PackageReference Include="Moderato.Layer.Domain" />
```

|Part|Why here|
|-|-|
|[Moderato.Layer.Domain.Shared](Moderato.Layer.Domain.Shared.md)|Results, strongly typed values (+ generator), shared string lengths, error keys (+ generator)|
|[Moderato.Domain](Moderato.Domain.md)|`AggregateRoot`, `IDomainEvent`|

## Rules
- All parts are BCL-only (MOD0503); generators are compiler-only and add no runtime dependency.
- Need control? Replace the layer package by its parts.
- [Architecture](../../dotnet-backend/references/architecture.md)
