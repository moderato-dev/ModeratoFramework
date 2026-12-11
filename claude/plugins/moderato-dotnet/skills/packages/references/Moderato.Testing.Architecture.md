# Moderato.Testing.Architecture

Convention tests for a module's test project: reflection over the module's assemblies, no external architecture library (ADR-0012). Every rule is one method; a failure lists all offenders.

## Install
1. `<PackageReference Include="Moderato.Testing.Architecture" />` (or via `Moderato.Layer.Testing`)
2. `using Moderato.Testing.Architecture;`

## Use
```csharp
// Banking.ConventionTests/BankingConventions.cs
public sealed class BankingConventions
{
    private readonly ModuleConventions _banking = ModuleConventions.For(module => module
        .DomainShared(typeof(AccountConstants).Assembly)
        .Domain(typeof(CustomerAccounts).Assembly)
        .ApplicationContracts(typeof(OpenAccountRequest).Assembly)
        .Application(typeof(OpenAccountHandler).Assembly)
        .Infrastructure(typeof(CustomerAccountsRepository).Assembly));

    [Fact]
    public void The_domain_is_pure() => _banking.DomainIsPure();

    [Fact]
    public void Handlers_take_a_cancellation_token() => _banking.HandlersTakeCancellationToken();

    [Fact]
    public void Every_integration_event_is_in_AsyncAPI() =>
        _banking.EveryIntegrationEventIsDocumented(asyncApi.MessageNames);   // names from the generated document
}
```

A failure reads:
```
Convention violated: Handlers take a CancellationToken.
  - Banking.Application.Accounts.CloseAccountHandler.HandleAsync
  - Banking.Application.Accounts.CloseAccountHandler.ReopenAsync
2 violation(s).
```

## Rules
Assemblies must be named like the projects (`Banking.Domain`, `Banking.Application.Contracts`, `Banking.Infrastructure.Database`, ...). A rule whose layer is not configured throws `InvalidOperationException` instead of passing.

|Rule (`convention-tests.md`)|Method|Input|
|-|-|-|
|Modules reference only other modules' `Application.Contracts`|`ModulesReferenceOnlyContracts()`|Assemblies. Also analyzer MOD0502|
|Domain has no infrastructure/ASP.NET Core/EF references|`DomainIsPure()`|Assemblies; `AllowDomainReferences("Acme.*")` for more BCL-only packages. Also MOD0503/0504|
|Handlers take `CancellationToken`|`HandlersTakeCancellationToken()`|Application assembly (public methods of `*Handler` classes)|
|Repositories never return `IQueryable`|`RepositoriesDoNotExposeIQueryable()`|Assemblies (`*Repository`, domain ports, public contracts). Also MOD0401|
|Booleans start with `Is`/`Has`/`Can`|`BooleansUseIsHasCanPrefix()`|Assemblies. Also MOD0201|
|Every integration event in AsyncAPI|`EveryIntegrationEventIsDocumented(names)`|Event names of the AsyncAPI document (waits for the AsyncAPI generator)|
|Every `DomainError` documented|`DomainErrorsAreDocumented(codes)`|Codes found in the error docs|
|Every `DomainError` translated|`DomainErrorsAreTranslated(keysByLocale)`|Translation keys per locale (waits for `Moderato.Localization`)|
|Every aggregate has audit config|`EveryAggregateHasAuditConfiguration(types)`|Aggregate types that are configured (waits for `Moderato.Auditing`)|
|List endpoints return `PagedResult<T>`|`ApiConventions.ListEndpointsReturnPagedResult(endpoints)`|`EndpointDescriptor` list: name, method, route, body type, `IsList` (below)|
|Every contract property has an example|`ApiConventions.EveryContractPropertyHasAnExample(properties)`|`SchemaProperty` list of the generated OpenAPI (below)|
|Framework versions match|`FrameworkConventions.VersionsMatch(root)`|Repository root: `global.json`, `package.json` (`@moderato/*`), `.claude/settings.json` marketplace `ref`|

Analyzer-owned only (not repeated): `DateTime.Now` (MOD0301), sealed-record errors (MOD0106), `CancellationToken` forwarding (CA2016), own-module layer direction (MOD0501).

API rules take plain values, so this package stays free of ASP.NET Core; map the app's own descriptions in the test (`factory` = the module's `WebApplicationFactory`):
```csharp
ApiConventions.ListEndpointsReturnPagedResult(EndpointCatalog.Describe(factory.Services)   // Moderato.AspNetCore.Endpoints
    .Select(e => new EndpointDescriptor(e.Name, e.HttpMethod, e.Route, e.ResponseType, e.IsList)));

var document = await OpenApiDocuments.GetAsync(factory.Services, cancellationToken: ct);   // Moderato.AspNetCore.OpenApi
ApiConventions.EveryContractPropertyHasAnExample(OpenApiDocuments.SchemaProperties(document)
    .Select(p => new SchemaProperty(p.Schema, p.Property, p.HasExample)));
```

## Limits
- References: direct assembly references only. Booleans: locals are not reflected; source-generator output (`[GeneratedCode]` and `file`-local types, e.g. OpenAPI XML comments, `[GeneratedRegex]`) is skipped.
- An error's code is read by building the error once with default arguments.
- A list endpoint is one declared `IsList` or one whose body is a bare collection (array, `IEnumerable`).

## Rules
- [Convention tests](../../dotnet-testing/references/convention-tests.md)
- [Architecture](../../dotnet-backend/references/architecture.md)
