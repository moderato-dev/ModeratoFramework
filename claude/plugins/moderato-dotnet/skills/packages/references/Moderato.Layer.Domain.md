# Moderato.Layer.Domain

Everything a module's `<M>.Domain` project needs in one reference: results, strongly typed IDs (+ generator), aggregates, error keys (+ generator).

## Install
1. `<PackageReference Include="Moderato.Layer.Domain" />` in `<M>.Domain`.
2. `<M>.Domain.Shared`: reference the parts instead (below): this package brings `Moderato.Domain`, which Domain.Shared must not see (MOD0504).

## Use
```xml
<!-- Banking.Domain.csproj -->
<PackageReference Include="Moderato.Layer.Domain" />

<!-- Banking.Domain.Shared.csproj: IDs, constants, errors; no aggregates -->
<PackageReference Include="Moderato.Results" />
<PackageReference Include="Moderato.StronglyTypedValues" />
<PackageReference Include="Moderato.StronglyTypedValues.Generators" />
<PackageReference Include="Moderato.Localization.Generators" />
```

|Part|Why here|
|-|-|
|[Moderato.Results](Moderato.Results.md)|`Result`, `DomainError`|
|[Moderato.StronglyTypedValues](Moderato.StronglyTypedValues.md) + [Moderato.StronglyTypedValues.Generators](Moderato.StronglyTypedValues.Generators.md)|`[StronglyTypedId]` types; generator as analyzer|
|[Moderato.Domain](Moderato.Domain.md)|`AggregateRoot`, `IDomainEvent`|
|[Moderato.Localization.Generators](Moderato.Localization.Generators.md)|Error keys checked against `locales/*.json`; its props come along (buildTransitive)|

## Rules
- All parts are BCL-only (MOD0503); generators are compiler-only and add no runtime dependency.
- Need control? Replace the layer package by its parts.
- [Architecture](../../dotnet-backend/references/architecture.md)
