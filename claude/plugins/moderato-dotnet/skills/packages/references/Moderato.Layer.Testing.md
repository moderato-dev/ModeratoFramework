# Moderato.Layer.Testing

Everything a test project needs: xUnit v3 on Microsoft.Testing.Platform, Moderato assertions and time helpers, SQL Server and web app fixtures, architecture rules.

## Install
1. `<PackageReference Include="Moderato.Layer.Testing" />` in a test project; no `xunit.v3` reference of your own (the version comes with this package).
2. Set `<OutputType>Exe</OutputType>` (xunit.v3 on Microsoft.Testing.Platform) and `<IsTestProject>true</IsTestProject>` (Moderato.Sdk's relaxed test rules, e.g. underscores in test names).

## Use
```xml
<!-- Banking.Tests.csproj -->
<PropertyGroup>
  <OutputType>Exe</OutputType>
  <IsTestProject>true</IsTestProject>
</PropertyGroup>
<PackageReference Include="Moderato.Layer.Testing" />
<ProjectReference Include="../../src/Banking/Banking.Module/Banking.Module.csproj" />
```

|Part|Why here|
|-|-|
|`xunit.v3`|Test framework and runner|
|[Moderato.Testing](Moderato.Testing.md)|`AssertSuccess`, `AssertFailure`, time helpers|
|[Moderato.Testing.Integration](Moderato.Testing.Integration.md)|`TestSqlServer`, `DatabaseFixture`, web app fixtures (Testcontainers, Docker)|
|[Moderato.Testing.Architecture](Moderato.Testing.Architecture.md)|Layer and module rules as tests|

## Rules
- Only in test projects: never in a library (xunit.v3 turns it into a test app).
- [Testing](../../dotnet-testing/SKILL.md)
