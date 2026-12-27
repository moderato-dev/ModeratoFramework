# Convention tests

Analyzers first (`Moderato.Analyzers`, feedback while typing); the rest via `Moderato.Testing.Architecture` (reflection, no external library). Two projects per app: the module's rules and the app's API rules.

## Banking as the example
- `FollowingTheModuleConventions` (`tests/Banking/tests/Banking.ConventionTests`): `ModuleConventions.For(m => m.DomainShared(..).Domain(..).ApplicationContracts(..).Application(..).Infrastructure(..).Api(..).Module(..))`, one `[Fact]` per rule. Generated per module by `moderato-module` (`FollowingThe<Module>Conventions` in the app's convention test project).
- `FollowingTheApiConventions`: `ApiConventions` rules fed by `EndpointCatalog.Describe(host.Services)` and the OpenAPI document of the host built with placeholder connection strings (`BankingHost`, nothing connects).
- `ServingTheBuiltOpenApiDocument`: the files in `<Host>/openapi/` (one per module, one combined) are the documents the running host serves, no more, no less.
- Locale input: the module's `locales/<lang>.json` texts per language, copied next to the test (`<None Include="…locales/*.json" Link="locales/…">`).
- The test csproj needs `<OutputType>Exe</OutputType>` and `<IsTestProject>true</IsTestProject>`.
- The app's root: `AppRootLocation` reads an `AssemblyMetadata` item of the test csproj (the output may lie outside the checkout):
<!-- snippet: module-folders -->
```csharp
// Banking.ConventionTests/KeepingEachModuleTogether.cs
public sealed class KeepingEachModuleTogether
{
    [Fact]
    public void Every_project_and_test_of_a_module_lies_in_its_folder() =>
        FrameworkConventions.ModulesKeepTheirProjectsTogether(AppRootLocation.AppRoot());
}
```
- No text column is `nvarchar(max)` by accident (enums, value objects and collections stored as text too): one test per DbContext on the host with placeholder connection strings (generated as `BoundingEvery<Module>StringColumn`):
<!-- snippet: string-column-lengths -->
```csharp
// Banking.ConventionTests/BoundingEveryStringColumn.cs
public sealed class BoundingEveryStringColumn(
    BankingHost host
) : IClassFixture<BankingHost>
{
    [Fact]
    public void Every_string_column_has_a_length_or_an_explicit_column_type() =>
        SchemaAssert.EveryStringColumnHasALength<BankingDbContext>(host.Services);
}
```
- Every aggregate is audited: one test per module (generated as `AuditingEvery<Module>Aggregate`); a new aggregate or unit type (`Domain`, `Domain.Shared`) without `audit.Entity<T>(...)` fails:
<!-- snippet: audited-aggregates -->
```csharp
// Banking.ConventionTests/AuditingEveryAggregate.cs
public sealed class AuditingEveryAggregate(
    BankingHost host
) : IClassFixture<BankingHost>
{
    [Fact]
    public void Every_aggregate_has_an_audit_configuration() =>
        ModuleConventions.For(module => module.Domain(typeof(Account).Assembly))
            .EveryAggregateHasAuditConfiguration(
                EntityFrameworkAuditing.AuditedTypes<BankingDbContext>(host.Services));
}
```
- Every entity says which unit type owns it, or that units share it (ADR-0065); passes in an app without `AddModeratoUnits()`, so every module has it (generated as `DeclaringTheUnitOfEvery<Module>Entity`):
<!-- snippet: unit-declarations -->
```csharp
// Banking.ConventionTests/DeclaringTheUnitOfEveryEntity.cs
public sealed class DeclaringTheUnitOfEveryEntity(
    BankingHost host
) : IClassFixture<BankingHost>
{
    [Fact]
    public void Every_entity_is_owned_by_a_unit_type_or_shared_across_units() =>
        UnitAssert.EveryEntityDeclaresItsUnit<BankingDbContext>(host.Services);
}
```

|Rule|Check|Also|
|-|-|-|
|Modules reference only other modules' `Application.Contracts`, a framework module's `.Contracts`, nothing of the audit module|`ModulesReferenceOnlyContracts()`|MOD0502|
|Domain has no infrastructure/ASP.NET Core/EF references|`DomainIsPure()`|MOD0503/0504|
|A `*Handler` implements `IQueryHandler` or `ICommandHandler`, nothing else public (not an `AuthorizationHandler<,>`); on purpose not: pass the type|`HandlersImplementTheContract(params exceptions)`|ADR-0072; CA2016 forwards the token|
|A use-case handler writes through one repository (ADR-0021); on purpose more: pass the type|`HandlersWriteThroughOneRepository(params exceptions)`|MOD0405 (two saves on one path)|
|Endpoints leave resource checks to the handler (no `IAuthorizationService`/`ICurrentUser` in `*.Api`)|`EndpointsLeaveResourceChecksToHandlers()`|ADR-0049|
|A use case with `[OnlyInApp]` has no tool for AI clients and takes no access token|`OnlyInAppUseCasesStayInTheApp()`|also refused at run time|
|A tool for AI clients: a permission, one use case, a page for a list|`ToolsAreThinAdapters()`|permission and page also checked at start|
|Repositories never return `IQueryable`|`RepositoriesDoNotExposeIQueryable()`|MOD0401|
|EF Core maps the aggregate itself, no row class (ADR-0050)|`AggregatesAreMappedDirectly()`|MOD0403 (no `JsonSerializer` in persistence)|
|No query goes past the tenant and unit filter: no unnamed `IgnoreQueryFilters()`, no raw SQL, no list over units with self-made `VisibleUnits`; on purpose: pass the type|`QueriesKeepTheIsolationFilters(params filteredByHand)`|ADR-0065; both filters also refuse at run time|
|Migrations assembly carries the marker (ADR-0005)|`MigrationsAssemblyIsMarked()`|`Migrations(...)`: `<M>.Database.Migrations`|
|Migration classes named after their version, in a `Migrations` folder|`MigrationsAreNumbered()`|`Migrations(...)`: `<M>.Database.Migrations`|
|Folder (= namespace) per aggregate: events `Events/`, errors `Errors/` (each `DomainError` nested in a static `<Aggregate>Errors`), event handlers `EventHandlers/`, jobs + args `Jobs/`; no folder per use case in Application/Api|`FoldersFollowTheAggregate()`|ADR-0001|
|Booleans start with `Is`/`Has`/`Can`/`Was`/`Had`|`BooleansUseVerbPrefix()`|MOD0201|
|Enums in contracts are strings on the wire|`EnumsAreStringsOnTheWire()`|[api.md](../../dotnet-backend/references/api.md)|
|Permissions are `<module>.<area>.<action>`, kebab-case (`hrModule` → `hr-module.…`)|`PermissionNamesFollowTheFormat(<Module>Names.Module)`|ADR-0039|
|Every `DomainError` translated in every language|`DomainErrorsAreTranslated(keysByLocale)`|MODL002/007 at build|
|Every audit key has a text in every language, and the action carries each value the text (or its `.short`) uses|`AuditKeysAreTranslated(textsByLocale)`|[audit.md](../../dotnet-backend/references/audit.md)|
|List endpoints return `PagedResult<T>`|`ApiConventions.ListEndpointsReturnPagedResult`||
|Every contract property has an example|`ApiConventions.EveryContractPropertyHasAnExample`||
|A response with an `ETag`, and the items of a list declared with `ProducesEditableItems()`, have an integer `version` property (ADR-0048)|`ApiConventions.ETagResponsesCarryAVersion`||
|Every integration event in AsyncAPI|`EveryIntegrationEventIsDocumented`|waits for the AsyncAPI generator|
|Every aggregate has audit config|`EveryAggregateHasAuditConfiguration(EntityFrameworkAuditing.AuditedTypes<TDbContext>(host.Services))`|one test per module|
|Every project of a module, tests included, lies in `src/<Module>/<Project>/` (ADR-0012)|`FrameworkConventions.ModulesKeepTheirProjectsTogether(root)`|once per app: `KeepingEachModuleTogether`|
|Framework versions match|`FrameworkConventions.VersionsMatch(root)`|framework repo|

Analyzer-owned, no test: `DateTime.Now` (MOD0301), real clock in tests (MOD0302), sealed-record errors (MOD0106), errors of one kind (MOD0107), layer direction (MOD0501), null guards inside the module (MOD0505), an audit scope in every handler that saves (MOD0803), `RequireIdempotencyKey` on creates (MOD0804), repeatable effects of handlers and jobs (MOD0602), mapping location (MOD0506), optional filters (MOD0404), comments (MOD0904/0905), discarded results (MOD0101), non-exhaustive error switches (MOD0103/0104).
Left to a test per receiver: the handler's own logic changes nothing the second time ([reliability.md](../../dotnet-backend/references/reliability.md#tests-every-receiver)).
