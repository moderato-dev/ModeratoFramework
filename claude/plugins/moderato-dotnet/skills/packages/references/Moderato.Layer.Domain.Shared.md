# Moderato.Layer.Domain.Shared

For `<M>.Domain.Shared`: everything the project needs in one reference (level 0, ADR-0042): results, strongly typed values (+ generator), shared string lengths, error keys (+ generator). Never `Moderato.Domain` (MOD0504).

## Install
1. `<PackageReference Include="Moderato.Layer.Domain.Shared" />` in `<M>.Domain.Shared`.
2. Multi-tenant apps: `<ModeratoMultiTenancy>true</ModeratoMultiTenancy>` adds [Moderato.MultiTenancy.Primitives](Moderato.MultiTenancy.Primitives.md) next to it ([Moderato.Sdk](Moderato.Sdk.md)).

## Use
```xml
<!-- Banking.Domain.Shared.csproj: IDs, value objects, constants, errors; no aggregates -->
<PackageReference Include="Moderato.Layer.Domain.Shared" />
```

|Part|Why here|
|-|-|
|[Moderato.Results](Moderato.Results.md)|`Result`, `DomainError`, error kinds|
|[Moderato.StronglyTypedValues](Moderato.StronglyTypedValues.md) + [Moderato.StronglyTypedValues.Generators](Moderato.StronglyTypedValues.Generators.md)|`[StronglyTypedId]`, `[ValueObject<T>]`; generator as analyzer|
|[Moderato.Contracts](Moderato.Contracts.md)|`StringLengths` for constants and domain checks|
|[Moderato.Localization.Generators](Moderato.Localization.Generators.md)|Error keys checked against `locales/*.json`; its props come along (buildTransitive)|

## Rules
- All parts are level 0; generators are compiler-only and add no runtime dependency.
- [Architecture](../../dotnet-backend/references/architecture.md)
