# Moderato.Layer.Contracts

Everything a module's `<M>.Application.Contracts` project needs: results, IDs, paging. BCL-only, so other modules and clients can reference the contracts.

## Install
1. `<PackageReference Include="Moderato.Layer.Contracts" />` in `<M>.Application.Contracts`.

## Use
```xml
<!-- Banking.Application.Contracts.csproj: requests, responses, integration events, per aggregate in Requests/, Responses/, Queries/, Events/ -->
<PackageReference Include="Moderato.Layer.Contracts" />
<ProjectReference Include="../Banking.Domain.Shared/Banking.Domain.Shared.csproj" />
```

|Part|Why here|
|-|-|
|[Moderato.Results](Moderato.Results.md)|Errors in the contract|
|[Moderato.StronglyTypedValues](Moderato.StronglyTypedValues.md) + [Moderato.StronglyTypedValues.Generators](Moderato.StronglyTypedValues.Generators.md)|Typed IDs and value objects in requests, responses and messages|
|[Moderato.Contracts](Moderato.Contracts.md)|`PageRequest`, `PagedResult`|

## Rules
- No generator: IDs are declared in Domain.Shared. Integration events are plain records (no messaging package needed).
- [Architecture](../../dotnet-backend/references/architecture.md)
