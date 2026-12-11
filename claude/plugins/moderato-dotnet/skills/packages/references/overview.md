# Package overview

Small packages, each with one job and only the dependencies of its layer. `Moderato.Layer.*` packages bundle them per layer for a quick start; replace a layer package by its parts when a project needs control. Versions always come from `Moderato.Sdk`. Build state per package: the `Status` line of its doc (skeletons are empty).

## Build
|Package|Contents|Depends on|
|-|-|-|
|`Moderato.Sdk`|MSBuild SDK: strict props, `.globalconfig`, `Moderato.*` versions, adds `Moderato.Analyzers` (opt out: `<ModeratoAnalyzers>false</ModeratoAnalyzers>`)|—|
|`Moderato.Analyzers`|`Is`/`Has`/`Can`, no `IQueryable` from repositories, no `DateTime.Now`, layer references; code fixes (assembly `Moderato.Analyzers.CodeFixes`, same package)|analyzer only|
|`Moderato.Templates`|`dotnet new` template pack: `moderato-app`, `moderato-module`, `moderato-feature` (installed, not referenced)|—|

## Core (BCL only)
|Package|Contents|
|-|-|
|`Moderato.Results`|`Result`, `DomainError`, `ConcurrencyConflictError`|
|`Moderato.Ids`|`IId<TSelf, TValue>` (static `From`), `IIdCatalog`, `IIdVisitor`|
|`Moderato.Ids.Generators`|Per ID: `IParsable`, `IId` implementation; per assembly: ID catalog|
|`Moderato.Domain`|`AggregateRoot`, `IDomainEvent`|
|`Moderato.Contracts`|`PageRequest`, `PagedResult`|
|`Moderato.Localization.Generators`|Translation keys from `DomainError`, analyzer for locale files|

## Application
Handlers see only `*.Abstractions`; the implementations are wired once in the host.

|Package|Contents|
|-|-|
|`Moderato.Context`|Execution context shared by requests, jobs and messages|
|`Moderato.MultiTenancy.Abstractions` · `Moderato.MultiTenancy`|`ITenantContext` · its implementation|
|`Moderato.Auditing.Abstractions` · `Moderato.Auditing`|`IAuditScope` · its implementation|
|`Moderato.Jobs.Abstractions` · `Moderato.Jobs`|`IJobScheduler` · job runtime|
|`Moderato.Jobs.InMemory` · `.Hangfire`|Job providers: in-memory (tests, local) · Hangfire|
|`Moderato.Messaging.Abstractions` · `Moderato.Messaging`|`IOutbox`, integration event envelope · dispatch runtime|
|`Moderato.Messaging.InProcess` · `.AzureServiceBus`|Transports: in-process (modular monolith, tests) · Azure Service Bus|
|`Moderato.Localization`|JSON + ICU `IStringLocalizer`|

## Edges
|Package|Contents|Depends on|
|-|-|-|
|`Moderato.Modularity`|`IModule`, `AddModule<T>()`|DI, Configuration abstractions|
|`Moderato.AspNetCore.ProblemDetails` · `.ETags` · `.Idempotency` · `.Auditing` · `.MultiTenancy` · `.OpenApi` · `.Endpoints`|One concern each; `.Endpoints` = `IModuleWithEndpoints`|ASP.NET Core|
|`Moderato.EntityFrameworkCore.Outbox` · `.Concurrency` · `.MultiTenancy` · `.Auditing` · `.Ids` · `.Idempotency`|One concern each|EF Core|
|`Moderato.AspNetCore.Bff`|Cookie BFF of `@moderato/shell`: OIDC code flow + PKCE, `/bff/*`, `X-CSRF` rule; opt-in in the host (not in a layer package)|ASP.NET Core OpenIdConnect|
|`Moderato.Http`|Token `DelegatingHandler` base, resilience defaults, trace/tenant propagation|`Microsoft.Extensions.Http.Resilience`|
|`Moderato.ServiceDefaults`|OpenTelemetry, log buffering, health checks, `ValidateOnBuild`|ASP.NET Core, OpenTelemetry|
|`Moderato.Functions`|Explicit HTTP triggers calling handlers (later)|Azure Functions worker|

## Modules
|Package|Contents|
|-|-|
|`Moderato.Modules.Audit.Contracts` · `Moderato.Modules.Audit`|Reusable audit module (ADR-0004): contracts · module|

## Testing
|Package|Contents|Depends on|
|-|-|-|
|`Moderato.Testing`|`Assert` extensions, time helpers|xUnit v3|
|`Moderato.Testing.Integration`|Testcontainers + `WebApplicationFactory` fixtures|Testcontainers, ASP.NET Core|
|`Moderato.Testing.Architecture`|Reflection-based layer and module rules (no external library)|—|

## Layer packages
|Package|Includes|
|-|-|
|`….Domain`|Results, Ids (+generator), Domain, Localization.Generators|
|`….Contracts`|Results, Ids, Contracts|
|`….Application`|Results, all `*.Abstractions`, Localization|
|`….Api`|all `AspNetCore.*`, Modularity|
|`….Infrastructure.EfCore`|all `EntityFrameworkCore.*`|
|`….Host`|ServiceDefaults|
|`….Testing`|all `Testing.*`|

## JavaScript
|Package|Contents|
|-|-|
|`@moderato/tsconfig` · `eslint-config`|Strict TS; strict-type-checked, Prettier, feature boundaries|
|`@moderato/ui-contracts` · `ui-tailwind`|Component contracts; reference adapter|
|`@moderato/shell` · `i18n`|Shell building blocks; ICU, typed keys|

Reusable business modules: `Moderato.Modules.<Name>.*` (e.g. `Moderato.Modules.Audit.Contracts`). `IModule` lives in `Moderato.Modularity`.
