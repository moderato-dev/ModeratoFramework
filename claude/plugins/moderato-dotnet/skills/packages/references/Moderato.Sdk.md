# Moderato.Sdk

MSBuild SDK with Moderato's build settings, analyzers and package versions.

## Install
 1. `global.json`: `"msbuild-sdks": { "Moderato.Sdk": "<version>" }`
2. `Directory.Build.props`: `<Sdk Name="Moderato.Sdk" />`
3. Remove `Moderato.*` and the third-party entries the SDK carries (`Moderato.ThirdParty.props`) from `Directory.Packages.props`.

## Contents

|Ships|Detail|
|-|-|
|Build|net11.0 default, nullable, implicit usings, warnings as errors, `AnalysisLevel` latest-all, code style in build, XML docs (CS1591 off; `InterceptorsNamespaces` for the native OpenAPI XML comment generator), build-time OpenAPI documents of modules named `<module>.json`, deterministic|
|Versions|Commit hash (`AssemblyInformationalVersion`, SourceLink) only in CI (`CI`/`TF_BUILD` → `ContinuousIntegrationBuild`): local builds stay incremental across commits, released builds stay traceable|
|Packages|Central package management + transitive pinning; `PackageVersion` of all `Moderato.*` and of the third-party packages the framework uses, security pins included (`Moderato.ThirdParty.props`: an app never copies them, it only lists packages of its own); adds `Moderato.Analyzers` (opt out: `ModeratoAnalyzers=false`)|
|XML docs|A host (`OutputType` Exe) copies the XML docs of its NuGet packages next to its assemblies (opt out: `ModeratoCopyPackageXmlDocs=false`)|
|Lock files|`packages.lock.json` per project; locked mode in CI (opt out: `ModeratoLockFiles=false`)|
|Rules|`Moderato.globalconfig` (CA1716 skips namespaces, so `<Module>.Domain.Shared` builds); `Moderato.Tests.globalconfig` (underscored test names, no `LoggerMessage`, no CA2000: fixtures and hosts own disposal, no CA1812: containers create test doubles) for projects with `<IsTestProject>true</IsTestProject>`; `Moderato.Migrations.globalconfig` (CA1707 off: `M_<yyyyMMdd>_<nnnn>_<Name>`) for projects named `*.Migrations`; an xUnit v3 test project also needs `<OutputType>Exe</OutputType>`|
|Tests|A project with `<IsTestProject>true</IsTestProject>` is never packed or published (`IsPackable`, `IsPublishable` false): tests lie beside the code in the module's folder|
|Local tools|`<IsPublishable>false</IsPublishable>` in the project file (web projects too): `dotnet publish` of the solution skips the project|
|Multitenancy|`ModeratoMultiTenancy` (default `false`; the app template sets `true`, `false` with `--single-tenant`) adds the multitenancy package next to each layer package (below)|
|Units|`ModeratoUnits` (default `false`) adds the unit packages the same way (below)|
|Gate rules|`ModeratoStrictAnalysis` (default `ContinuousIntegrationBuild`) adds `Moderato.Strict.globalconfig`: expensive rules a skill already prevents run in CI and in a local verify (`dotnet build -p:ModeratoStrictAnalysis=true`), not every build. None yet|

## Analyzers
`Moderato.Analyzers` is added to every project. Opt out per project with `<ModeratoAnalyzers>false</ModeratoAnalyzers>`, only with a reason in the project file and human approval.

```xml
<PropertyGroup>
  <!-- Reason: generated client project, rules do not apply. -->
  <ModeratoAnalyzers>false</ModeratoAnalyzers>
</PropertyGroup>
```

## Multitenancy (opt-in)
Set once in the app's `Directory.Build.props`: `<ModeratoMultiTenancy>true</ModeratoMultiTenancy>`. Like `UseWPF` in `Microsoft.NET.Sdk`, the property adds references (ADR-0042); NuGet dependencies of a layer package are static, so the layer packages leave the family out.

|Project references|Gets|
|-|-|
|`Moderato.Layer.Domain.Shared` · `.Domain` · `.Contracts`|`Moderato.MultiTenancy.Primitives` (`TenantId`)|
|`Moderato.Layer.Application`|`Moderato.MultiTenancy.Abstractions`|
|`Moderato.Layer.Api`|`Moderato.MultiTenancy.AspNetCore`|
|`Moderato.Layer.Infrastructure.EfCore`|`Moderato.MultiTenancy.EntityFrameworkCore`|
|`Moderato.Layer.Host`|`Moderato.MultiTenancy`|

`Moderato.Layer.Module` gets nothing: the `<M>.Module` project has the family through its `<M>.Api` and `<M>.Infrastructure` references. A project that lists packages by hand, or already references the family package, gets nothing extra. Proof: `scripts/tests/sdk.test.mjs`.

## Units (opt-in)
`<ModeratoUnits>true</ModeratoUnits>`, the same way, with or without multitenancy ([units.md](../../dotnet-backend/references/units.md)):

|Project references|Gets|
|-|-|
|`Moderato.Layer.Domain.Shared` · `.Domain` · `.Contracts`|`Moderato.Units.Primitives`|
|`Moderato.Layer.Infrastructure.EfCore`|`Moderato.Units.EntityFrameworkCore`|
|`Moderato.Layer.Application`|`Moderato.Units.Abstractions`|
|`Moderato.Layer.Api`|`Moderato.Units.AspNetCore`|
|`Moderato.Layer.Host`|`Moderato.Units`, `Moderato.Units.AspNetCore`|

## Lock files
- Every project gets `packages.lock.json`; commit it. CI restores in locked mode: a stale lock file fails the build.
- After a version change: `dotnet restore --force-evaluate`, commit the updated lock files in the same PR.
- Opt out per project with `<ModeratoLockFiles>false</ModeratoLockFiles>`, only with a reason in the project file and human approval.

## Rules
- [platform.md](../../dotnet-backend/references/platform.md)
