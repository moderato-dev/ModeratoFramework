# Package overview

Small packages, each with one job and only the dependencies of its layer. `Moderato.Layer.*` packages bundle them per layer for a quick start; replace a layer package by its parts when a project needs control. Versions always come from `Moderato.Sdk`. Every package has a doc `<Package>.md` in this folder (also its nupkg README).

## Build
|Package|Contents|Depends on|
|-|-|-|
|`Moderato.Sdk`|MSBuild SDK: strict props, `.globalconfig`, lock files, `Moderato.*` versions, adds `Moderato.Analyzers` (opt out: `<ModeratoAnalyzers>false</ModeratoAnalyzers>`)|—|
|`Moderato.Analyzers`|`MOD0xxx`: results (never discard, exhaustive switches), `Is`/`Has`/`Can`/`Was`/`Had`, no `IQueryable` from repositories, no `DateTime.Now`, layer and module references; code fixes (`Moderato.Analyzers.CodeFixes`, same package)|analyzer only|
|`Moderato.Templates`|`dotnet new` template pack: `moderato-app`, `moderato-module`, `moderato-feature` (installed, not referenced)|—|

## Core (BCL only)
|Package|Contents|
|-|-|
|`Moderato.Results`|`Result<T, TError>`, `Result<TError>`, `DomainError`, error kinds (`NotFoundError`, `RuleViolationError`, …), `ConcurrencyConflictError`, `StaleVersionError`|
|`Moderato.StronglyTypedValues`|`[StronglyTypedId]`, `IStronglyTypedValue<TSelf, TValue>`, `IId<TSelf, TValue>`, `IStronglyTypedValueCatalog`, `IStronglyTypedValueVisitor`, `AddStronglyTypedValues`, `[ValueObject<TValue>]`, `IValueObject`, JSON converter bases|
|`Moderato.StronglyTypedValues.Generators`|Per ID: `IParsable`, `IId` implementation, `[JsonConverter]`; per value object: `Create`, `TryCreate`, `From`, parsing, `[JsonConverter]`; per assembly: `<Module>StronglyTypedValues.Catalog`|
|`Moderato.Domain`|`AggregateRoot`, `IDomainEvent`|
|`Moderato.Contracts`|`PageRequest`, `PagedResult`|
|`Moderato.Localization.Generators`|Translation keys from `DomainError`, `MODL0xx` analyzer for locale files|

## Application
Handlers see only `*.Abstractions`; the implementations are wired once in the host.

|Package|Contents|
|-|-|
|`Moderato.Context`|Execution context (trace, culture, user, tenant, audit scope) shared by requests, jobs and messages|
|`Moderato.MultiTenancy.Abstractions` · `Moderato.MultiTenancy`|`TenantId`, `ITenantContext`, `ITenantCatalog` · implementation|
|`Moderato.Auditing.Abstractions` · `Moderato.Auditing`|`IAuditScope`, audit policy · implementation|
|`Moderato.Jobs.Abstractions` · `Moderato.Jobs`|`IJob<TArgs>`, `IJobScheduler` · job runtime|
|`Moderato.Jobs.InMemory` · `.Hangfire`|Job adapters: in-memory (tests, local) · Hangfire|
|`Moderato.Messaging.Abstractions` · `Moderato.Messaging`|`IOutbox`, handlers, `MessageOutcome` · registration, relay, pump|
|`Moderato.Messaging.InProcess` · `.AzureServiceBus`|Transports: in-process (modular monolith, tests) · Azure Service Bus|
|`Moderato.Localization`|JSON + ICU `IStringLocalizer`|

## Edges
Edge packages that map to HTTP depend on `Moderato.AspNetCore.Endpoints` (metadata, module group) and `Moderato.Localization` (translated problems).

|Package|Contents|Depends on|
|-|-|-|
|`Moderato.Modularity`|`IModule`, `AddModule<T>()`|DI, Configuration abstractions|
|`Moderato.AspNetCore.Endpoints`|`IEndpoint`, `IModuleWithEndpoints`, `MapModules`, `MapQuery`, permissions, header metadata|`Modularity`, `Contracts`|
|`Moderato.AspNetCore.ProblemDetails` · `.ETags` · `.Idempotency` · `.Auditing` · `.MultiTenancy` · `.OpenApi`|One concern each (problems, ETag/If-Match/PATCH, `Idempotency-Key`, `.Audited`, user + tenant resolution, OpenAPI 3.2)|ASP.NET Core, `.Endpoints`/`Localization`|
|`Moderato.AspNetCore.Identity`|App users + logins on the BFF session: sign-in policies, `IAppUserResolver`, one role source, role providers, role refresh, persona sign-in (ADR-0036); opt-in in the host|`.Bff`|
|`Moderato.AspNetCore.Bff`|Cookie BFF of `@moderato/shell`: OIDC code flow + PKCE, `/bff/*`, `X-CSRF` rule; opt-in in the host (not in a layer package)|ASP.NET Core OpenIdConnect, `.MultiTenancy`, `.Endpoints`|
|`Moderato.EntityFrameworkCore.Outbox` · `.Concurrency` · `.MultiTenancy` · `.Auditing` · `.StronglyTypedValues` · `.Idempotency`|One concern each|EF Core (SQL Server)|
|`Moderato.Migrations`|FluentMigrator runner per module (`ModuleMigrations`, `ModuleVersionTable`), frozen framework table scripts; for `<M>.Database.Migrations` and the Migrator, never the host|FluentMigrator (SQL Server)|
|`Moderato.Http`|Token `DelegatingHandler` base, resilience defaults, trace/tenant propagation|`Microsoft.Extensions.Http.Resilience`, `Context`|
|`Moderato.ServiceDefaults`|OpenTelemetry, per-request log buffering, health, `ValidateOnBuild`, limits, headers, CORS, rate limits (no Aspire, no service discovery)|ASP.NET Core, OpenTelemetry, `Messaging`, `Jobs`|
|`Moderato.Functions`|Explicit HTTP triggers calling handlers (later)|Azure Functions worker|

## Modules
|Package|Contents|
|-|-|
|`Moderato.Modules.Audit.Contracts` · `Moderato.Modules.Audit` · `.Migrations`|Reusable audit module (ADR-0004): wire contract `<module>.audit-recorded.v1` and `QUERY /api/moderato/audit/records` types · the module · its migrations (for the app's Migrator)|

## Testing
|Package|Contents|Depends on|
|-|-|-|
|`Moderato.Testing`|`AssertSuccess`, `AssertFailure().Is<T>()`, `AssertRaised<T>()`|xUnit v3 assert|
|`Moderato.Testing.Integration`|`TestSqlServer` (`MODERATO_TEST_SQL` → Testcontainers → fail), `ApiFixture`, test sign-in, HTTP assertions|Testcontainers, ASP.NET Core testing|
|`Moderato.Testing.Integration.EntityFrameworkCore`|`SchemaAssert`: the migrated schema vs the EF Core model (ADR-0005)|EF Core (SQL Server)|
|`Moderato.Testing.Architecture`|Reflection-based layer, module and API rules (no external library)|—|

## Layer packages
|Package|Includes|
|-|-|
|`….Domain`|Results, StronglyTypedValues (+generator), Domain, Localization.Generators|
|`….Contracts`|Results, StronglyTypedValues, Contracts|
|`….Application`|Results, Context, all `*.Abstractions` (multi-tenancy, auditing, jobs, messaging), Localization|
|`….Api`|`AspNetCore.*` except `.Bff` (Endpoints, ProblemDetails, OpenApi, ETags, Idempotency, MultiTenancy, Auditing)|
|`….Infrastructure.EfCore`|all `EntityFrameworkCore.*` (StronglyTypedValues, Concurrency, MultiTenancy, Outbox, Auditing, Idempotency) + Messaging|
|`….Host`|Modularity, ServiceDefaults, Context, MultiTenancy, Auditing, Messaging + InProcess, Jobs + InMemory|
|`….Testing`|all `Testing.*` + xunit.v3|

## JavaScript (`src/js/packages`)
|Package|Contents|
|-|-|
|`@moderato/tsconfig` · `eslint-config`|Strict TS; strict-type-checked, Prettier, feature boundaries|
|`@moderato/api`|OpenAPI types and client (ProblemDetails, ETag, idempotency key, `QUERY`), query key factory, `moderato-api` generator|
|`@moderato/ui-contracts` · `ui-tailwind`|Component contracts; reference adapter (Tailwind tokens, BEM CSS modules)|
|`@moderato/shell`|Shell building blocks: BFF auth, routing, forms, error boundaries|
|`@moderato/i18n`|ICU subset, typed keys, Vite type generator, locale validator|
|`@moderato/generators`|`turbo gen moderato-feature`|
|`@moderato/size-budget`|Gzipped bundle budgets that fail the build|

Reusable business modules: `Moderato.Modules.<Name>.*`. `IModule` lives in `Moderato.Modularity`.
