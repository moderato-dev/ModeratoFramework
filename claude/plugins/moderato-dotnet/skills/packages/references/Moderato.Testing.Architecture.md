# Moderato.Testing.Architecture

Convention tests for a module's test project: reflection over the module's assemblies, no external architecture library (ADR-0012). Every rule is one method; a failure lists all offenders.

## Install
1. `<PackageReference Include="Moderato.Testing.Architecture" />` (or via `Moderato.Layer.Testing`)
2. `using Moderato.Testing.Architecture;`

## Use
<!-- snippet: module-conventions -->
```csharp
// Banking.ConventionTests/FollowingTheModuleConventions.cs
public sealed class FollowingTheModuleConventions
{
    private static readonly ModuleConventions Banking = ModuleConventions.For(module => module
        .DomainShared(typeof(BankingNames).Assembly)
        .Domain(typeof(Account).Assembly)
        .ApplicationContracts(typeof(BankingPermissions).Assembly)
        .Application(typeof(DepositHandler).Assembly)
        .Infrastructure(typeof(BankingDbContext).Assembly, typeof(SanctionsScreeningClient).Assembly)
        .Api(typeof(Banking.Api.BankingPolicies).Assembly)
        .Module(typeof(Banking.Module.BankingModule).Assembly)
        .Migrations(typeof(Banking.Database.Migrations.BankingMigrations).Assembly));

    [Fact]
    public void The_domain_sees_only_the_BCL_and_the_framework_kernel() => Banking.DomainIsPure();

    [Fact]
    public void Other_modules_are_reached_only_through_their_contracts() => Banking.ModulesReferenceOnlyContracts();

    [Fact]
    public void Every_handler_implements_the_contract() => Banking.HandlersImplementTheContract();

    [Fact]
    public void Every_use_case_saves_through_one_repository() => Banking.HandlersWriteThroughOneRepository();

    [Fact]
    public void Endpoints_leave_resource_checks_to_the_handlers() => Banking.EndpointsLeaveResourceChecksToHandlers();

    [Fact]
    public void No_repository_port_or_contract_exposes_IQueryable() => Banking.RepositoriesDoNotExposeIQueryable();

    [Fact]
    public void EF_Core_maps_the_aggregates_without_row_classes() => Banking.AggregatesAreMappedDirectly();

    // … the same for the isolation filters, migrations marker, folders, booleans and enums (table below)

    [Fact]
    public void Permissions_are_module_area_action() => Banking.PermissionNamesFollowTheFormat(BankingNames.Module);

    [Fact]
    public void Every_domain_error_is_translated_in_English_and_Dutch() =>
        Banking.DomainErrorsAreTranslated(new Dictionary<string, IEnumerable<string>>
        {
            ["en"] = TextsOf("en").Keys,
            ["nl"] = TextsOf("nl").Keys,
        });

    // … AuditKeysAreTranslated the same way; TextsOf(locale): the texts by key of locales/<locale>.json
}
```

A failure reads:
```
Convention violated: A use-case handler implements IQueryHandler<TQuery, TResult> or ICommandHandler<TCommand, TResult> and has no other public method (ADR-0072).
  - Banking.Application.Accounts.OpenAccountHandler implements neither
  - Banking.Application.Accounts.CloseAccountHandler.ReopenAsync is beside the contract
2 violation(s).
```

## Rules
Assemblies must be named like the projects (`Banking.Domain`, `Banking.Application.Contracts`, `Banking.Infrastructure.Database`, ...). A rule whose layer is not configured throws `InvalidOperationException` instead of passing.

|Rule (`convention-tests.md`)|Method|Input|
|-|-|-|
|Modules reference only other modules' `Application.Contracts`, a framework module's `.Contracts`, nothing of the audit module|`ModulesReferenceOnlyContracts()`|Assemblies. Also analyzer MOD0502|
|Domain has no infrastructure/ASP.NET Core/EF references|`DomainIsPure()`|Assemblies; `AllowDomainReferences("Acme.*")` for more BCL-only packages. Also MOD0503/0504|
|A use-case handler implements `IQueryHandler` or `ICommandHandler`, nothing else public (ADR-0072)|`HandlersImplementTheContract(params exceptions)`|Application assembly: `*Handler` classes, not an `AuthorizationHandler<,>`|
|A use-case handler writes through one repository (ADR-0021)|`HandlersWriteThroughOneRepository(params exceptions)`|Application assembly: `IQueryHandler`, `ICommandHandler` and `IIntegrationEventHandler<T>`; calls of `Save…Async`, `Add…Async`, `Update…Async`, `Delete…Async`, `Remove…Async` on a `*Repository`, in private methods and lambdas too. Two saves on one path: MOD0405|
|Endpoints leave resource checks to the handler (ADR-0049)|`EndpointsLeaveResourceChecksToHandlers()`|Api assembly: no method, lambda, constructor, field or property takes `IAuthorizationService` or `ICurrentUser`|
|A use case with `[OnlyInApp]` stays in the app (ADR-0067)|`OnlyInAppUseCasesStayInTheApp()`|Api assembly: a class with `[McpServerTool]` or `[McpServerResource]` methods, or an endpoint with `AcceptAccessToken()`/`RequireAccessToken()`, uses no marked handler, also not through another class of the assembly|
|A tool for AI clients is a thin adapter (ADR-0067)|`ToolsAreThinAdapters()`|Api assembly: each `[McpServerTool]` method names a permission (`[Authorize(Policy = …)]` or `[AllowAnonymous]`), calls one `*Handler` of the Application assembly (none for a tool that answers `InAppAction`) and no port or domain type, and answers a list as `PagedResult<T>` with a `PageRequest`|
|Repositories never return `IQueryable`|`RepositoriesDoNotExposeIQueryable()`|Assemblies (`*Repository`, domain ports, public contracts). Also MOD0401|
|EF Core maps the aggregate itself (ADR-0050)|`AggregatesAreMappedDirectly(params separateModels)`|Infrastructure assemblies: no `<Aggregate>Row`, no `ToDomain` returning an aggregate outside a `*Repository`; a kept persistence model is passed. JSON columns by hand: MOD0403|
|No query goes past the tenant and unit filter (ADR-0065)|`QueriesKeepTheIsolationFilters(params filteredByHand)`|Infrastructure assemblies: no `IgnoreQueryFilters()` without names or with `Moderato.Tenant`/`Moderato.Unit`, no `ExecuteSql*`, `SqlQuery*`, `GetDbConnection`, `new SqlConnection`; Application and Infrastructure: no `VisibleUnits.Everywhere`/`Of` (a list over units takes them from `IUnitAccess`); a type whose SQL names the tenant and the unit itself is passed|
|Migrations assembly carries `[assembly: ModuleMigrationsAssembly]` with its own migrations type (ADR-0005); its migrations are named `M_<yyyyMMdd>_<nnnn>_<Name>` after their version, in a `Migrations` folder|`MigrationsAssemblyIsMarked()`, `MigrationsAreNumbered()`|The `<M>.Database.Migrations` assembly (`module.Migrations(...)`); without the marker the Migrator skips the module|
|Folder (= namespace) per aggregate: domain events `<Area>.Events`, errors (`DomainError`, `*Error` union) `<Area>.Errors`, event handlers `<Area>.EventHandlers`, jobs + args `<Area>.Jobs`; Application/Api no deeper than `<Area>`|`FoldersFollowTheAggregate()`|Domain, Domain.Shared, Application, Api (the configured ones)|
|Booleans start with `Is`/`Has`/`Can`/`Was`/`Had`|`BooleansUseVerbPrefix()`|Assemblies. Also MOD0201|
|Enums are strings on the wire|`EnumsAreStringsOnTheWire()`|Application.Contracts: every enum in a property of its types, at any depth (nullable, list, dictionary value, nested type of another assembly), has `[JsonConverter(typeof(JsonStringEnumConverter<T>))]` on the enum or the property; an ignored property and a type with its own converter are skipped|
|Permissions are `<module>.<area>.<action>` (area optional), kebab-case|`PermissionNamesFollowTheFormat(module)`|`<Module>Permissions` in Application.Contracts (`customerCare` → `CustomerCarePermissions`, any casing; permissions start with `customer-care.`): its `public const string`s and its static `All` (ADR-0039)|
|Every integration event in AsyncAPI|`EveryIntegrationEventIsDocumented(names)`|Event names of the AsyncAPI document (waits for the AsyncAPI generator)|
|Every `DomainError` documented and translated|`DomainErrorsAreDocumented(codes)` · `DomainErrorsAreTranslated(keysByLocale)`|Codes found in the error docs · translation keys per locale (waits for `Moderato.Localization`)|
|Every audit key (`audit.<area>.<action>`) has a text in every locale, and the action carries the values the text uses|`AuditKeysAreTranslated(textsByLocale)`|All configured assemblies + the texts by key per locale. A value counts as carried when the class that uses the key names it (`["reason"] = …`, lambdas included); `<key>.short` is checked too|
|Every aggregate has audit config|`EveryAggregateHasAuditConfiguration(types)`|`EntityFrameworkAuditing.AuditedTypes<TDbContext>(host.Services)`: the types of `audit.Entity<T>(...)`. Aggregates and unit types (`: Unit`) of `Domain` and of the `Domain.Shared` next to it, found by its name|
|Every message handler is registered; every subscribed integration event has a publisher in the app|`MessagingConventions`: `EveryHandlerIsRegistered(registry, assemblies)` · `EverySubscribedEventIsPublished(registry, publishedElsewhere)`|The app's `IMessagingRegistry` + the modules' Application assemblies (`IIntegrationEventHandler<T>`, `IDomainEventHandler<T>`) · the registry of all modules (web + worker); event types published outside the app listed explicitly|
|List endpoints return `PagedResult<T>`|`ApiConventions.ListEndpointsReturnPagedResult(endpoints)`|`EndpointDescriptor` list: name, method, route, body type, `IsList` (below)|
|Every contract property has an example|`ApiConventions.EveryContractPropertyHasAnExample(properties)`|`SchemaProperty` list of the generated OpenAPI (below)|
|A response with an `ETag`, and the items of a list declared with `ProducesEditableItems()`, have an integer `version` property (ADR-0048: clients send it as `If-Match`)|`ApiConventions.ETagResponsesCarryAVersion(responses)`|`ETagResponse` list from `OpenApiDocuments.ETagResponses(document)`; every response with an `ETag` header and an `application/json` body (a 304 has none), per status code; only the schema's own properties; items are checked only when the operation declares `x-moderato-editable-items`|
|Every subscription and job has a host (ADR-0044)|`HostConventions.EverySubscriptionAndJobHasAHost(web.Services, worker.Services)`|Each host built as deployed; per subscription a host with `MessageReceiving.IsEnabled` that has it, per job a host with `JobProcessing.IsEnabled`; a host whose adapter does not cross processes (in-process, in-memory) only covers its own; no host given fails; fails with the subscriptions and jobs no host runs|
|The host loads no migrations (ADR-0005)|`HostConventions.HostLoadsNoMigrations(typeof(Program).Assembly)`|Host assembly; walks its references (not System/Microsoft) and reads its `deps.json` when present; fails on `FluentMigrator*` or `*.Migrations` with the reference path|
|Every project of a module (`<Module>.*`, a module = a `<Module>.Module` project) lies in `src/<Module>/<Project>/`, tests included (ADR-0012)|`FrameworkConventions.ModulesKeepTheirProjectsTogether(root)`|Repository root (`AppRootLocation`, `convention-tests.md`). In an app named like its module, `.Host`, `.Worker`, `.Migrator`, `.ConventionTests` and `.FlowTests` belong to the app|
|A module with its layers in one project keeps them apart by namespace (ADR-0012)|`FrameworkConventions.ModuleLayersPointInwards(assembly)`|The module's assembly: `<Assembly>.Domain` ← `.Application` ← `.Infrastructure`, `.Api`; only `.Infrastructure` uses the database provider; signatures and method bodies; no layer namespace = nothing to check. For framework modules (`Moderato.Modules.*`); an app's module has a project per layer (MOD0501)|
|Framework versions match|`FrameworkConventions.VersionsMatch(root)`|Repository root: `global.json`, `package.json` (`@moderato-dev/*`), `.claude/settings.json` marketplace `ref`|

Analyzer-owned only (not repeated): `DateTime.Now` (MOD0301), sealed-record errors (MOD0106), `CancellationToken` forwarding (CA2016), own-module layer direction (MOD0501).

API rules take plain values, so this package stays free of ASP.NET Core; map the app's own descriptions in the test (`host` = the app's test host):
<!-- snippet: api-conventions -->
```csharp
// Banking.ConventionTests/FollowingTheApiConventions.cs — endpoints from Moderato.AspNetCore.Endpoints, the document from Moderato.AspNetCore.OpenApi.
public sealed class FollowingTheApiConventions(
    BankingHost host
) : IClassFixture<BankingHost>
{
    [Fact]
    public void Every_list_endpoint_answers_a_page() =>
        ApiConventions.ListEndpointsReturnPagedResult(EndpointCatalog.Describe(host.Services)
            .Select(endpoint => new EndpointDescriptor(
                endpoint.Name, endpoint.HttpMethod, endpoint.Route, endpoint.ResponseType, endpoint.IsList)));

    [Fact]
    public async Task Every_contract_property_has_an_example()
    {
        var document =
            await OpenApiDocuments.GetAsync(host.Services, cancellationToken: TestContext.Current.CancellationToken);

        ApiConventions.EveryContractPropertyHasAnExample(OpenApiDocuments.SchemaProperties(document)
            .Select(property => new SchemaProperty(property.Schema, property.Property, property.HasExample)));
    }

    [Fact]
    public async Task Every_response_with_an_ETag_has_a_version()
    {
        var document =
            await OpenApiDocuments.GetAsync(host.Services, cancellationToken: TestContext.Current.CancellationToken);

        ApiConventions.ETagResponsesCarryAVersion(OpenApiDocuments.ETagResponses(document)
            .Select(response => new ETagResponse(response.Operation, response.HasVersion)));
    }
}
```

## Limits
- References: direct assembly references only. `ModuleLayersPointInwards` does not see a constant of another layer (the compiler copies its value). Booleans: locals are not reflected; source-generator output (`[GeneratedCode]` and `file`-local types, e.g. OpenAPI XML comments, `[GeneratedRegex]`) is skipped.
- `AuditKeysAreTranslated` does not see that a value is only sometimes there: add the `.short` text yourself. Two keys in one class share their values.
- An error's code is read by building the error once with default arguments. A list endpoint is one declared `IsList` or one whose body is a bare collection (array, `IEnumerable`).

## Rules
- [Convention tests](../../dotnet-testing/references/convention-tests.md) · [Architecture](../../dotnet-backend/references/architecture.md)
