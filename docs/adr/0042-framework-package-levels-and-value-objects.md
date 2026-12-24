# ADR-0042: Package dependency levels, generated value objects, no error shortcuts

Accepted · framework · 2026-12-16

Amends ADR-0012 (package structure), ADR-0019 (where the messaging adapter ports live) and ADR-0023 (typed IDs) when accepted. Settles #27.

## In short
- **Four package levels by reusability**, each package on exactly one: **level 0** (no dependencies beyond the BCL and other level-0 packages: reusable in every project of every app, incl. `Domain.Shared`, contracts, messages: `Results`, `StronglyTypedValues` + its generator, `Contracts`, and the families' `.Primitives`), **level 1** (framework building blocks without third-party or host technology: `Domain`, `Context`, `Modularity`, `Localization`, the families' `.Abstractions` and runtime packages `MultiTenancy`, `Auditing`, `Idempotency`, `Jobs`, `Messaging`, and their in-memory adapters), **level 2** (integrations that bind a technology: `AspNetCore.*`, `EntityFrameworkCore.*`, `Http`, `ServiceDefaults`, `Jobs.Hangfire`, `Messaging.AzureServiceBus`, `Testing.*`), **level 3** (reusable business modules `Modules.*`). Build tooling (`Sdk`, `Analyzers`, `Templates`) and bundles (`Layer.*`, no code) stand outside.
- **Rule:** a package depends only on lower levels; on its own level, only on its own family, another family's `.Abstractions` or a named foundation; modules use each other only through their contracts (ADR-0001). Enforced by a repo test reading the `ProjectReference` graph (`scripts/lib/packages.mjs` is the one home of the level table) and the same test over `src/web` `package.json`.
- **Amendment (#140, 2026-12-17):** the `Testing` family may reference the other level-2 families: `Testing.Integration`'s module host composes a host from them as an app's `Program` does. Only tests reference `Testing.*` (the level test refuses any other package), so no runtime package gains a sideways dependency.
- **Two violations today:** `EntityFrameworkCore.Auditing` → `Modules.Audit.Contracts` (upward) and `EntityFrameworkCore.Idempotency` → `AspNetCore.Idempotency` (sideways). Fix: the audit wire contract moves to the new level-0 package `Auditing.Primitives`; the idempotency store port moves to a new level-1 package `Idempotency.Abstractions`.
- **Value objects (#27):** `[ValueObject<string>] readonly partial record struct EmailAddress;` (no positional `Value`: the generator owns the private constructor, so neither `new` nor `with` bypasses validation) with an own `Validate` returning a specific error (an error-kind record, usually `InvalidError`); the generator adds `Create` → `Result<TSelf, TError>`, native `IParsable`/`ISpanParsable` (`TryParse` = the bool/out variant minimal APIs bind), `From` (trusted, no validation) and catalog entry. Validated at the edge: the JSON converter, generated as `[JsonConverter]` on the type (invalid → 400 Problem Details naming the field; contract members of a value-object type are required) and `TryParse` binding (400 naming the parameter, generic message). Declared in `Domain.Shared`, so contracts, API and messages use them.
- **One catalog for IDs and value objects:** umbrella word **strongly typed value**: `IStronglyTypedValue<TSelf, TValue>`, `<Module>StronglyTypedValues.Catalog`, a visitor with `VisitId` / `VisitValueObject`, `AddStronglyTypedValues`; package `Moderato.Ids` → `Moderato.StronglyTypedValues` (+ `.Generators`, `EntityFrameworkCore.StronglyTypedValues`).
- **Split by audience (owner, 2026-12-16):** per family, `Moderato.<Family>.Primitives` (level 0) holds the primitive and value types that travel into `Domain.Shared`, contracts and messages; `Moderato.<Family>.Abstractions` (level 1) holds the interfaces app code calls; ports only adapters implement move to the runtime package (`Moderato.Messaging`, `Moderato.Auditing`, `Moderato.Jobs`), as `Jobs` already does with `IJobBackend` (ADR-0020). A `.Primitives` package exists only where a family has such types: **`MultiTenancy.Primitives`** (`TenantId`) and **`Auditing.Primitives`** (audit record model and wire contract); `Messaging`, `Jobs` and `Idempotency` get none.
- **Amendment (#421):** `TenantId` is a `[StronglyTypedId(GuidKind.V7)]`; the text rules, `[ValueObject<string>]` and the error move to `TenantSlug` (`InvalidTenantSlugError`), ADR-0064.
- **`TenantId`** stays in the multitenancy family, in `MultiTenancy.Primitives`, generated with `[ValueObject<string>]`. Level 0, so `Domain.Shared` and contracts may reference it; the term "contract-safe package" goes away.
- **Layer packages bundle per project layer:** a module project references one `Moderato.Layer.<ProjectLayer>` package and gets the right set (`Layer.Domain.Shared`, `Layer.Domain`, `Layer.Contracts`: level 0 incl. `.Primitives`; `Layer.Application`: the `.Abstractions`). Multitenancy is opt-in through one MSBuild property, `ModeratoMultiTenancy`, read by `Moderato.Sdk` (recommended over add-on layer packages).
- **No `CommonErrors.NotFound(...)` shortcuts:** concrete module errors stay one-line specific records (`OrderNotFoundError(OrderId Id) : NotFoundError`) so union switches, translation keys and typed parameters keep working.

## Context
- Owner, 2026-12-16: the first sketch compared the packages with frontend atomic design ("atoms", "molecules") to show reusability; the names themselves are not wanted. What matters: which packages every app can reuse, which build on them, and that dependencies only point down. ADR-0012 says "only the dependencies of their layer", but the layers were never listed as a rule, and the overview groups (Core, Application, Edges) and the solution folders (`scripts/lib/packages.mjs`: `CORE`, `APPLICATION`, `EDGES`) disagree: `Localization` is Core in the script and Application in the overview; `Modularity` is Application in the script and Edges in the overview.
- "Layer" already means two things: a module's project layer (`Domain`, `Application`, `Api`) and the bundles `Moderato.Layer.*`. A third meaning would make names ambiguous, so this ADR uses **package level** (numbered, lower = fewer dependencies, more reusable).
- #27: validated values (`TenantId`, Banking's `CustomerName`) are hand-written: `Create`, parsing, JSON, EF, OpenAPI each time. #25 renamed IDs to `[StronglyTypedId]` / `AddStronglyTypedIds` / `<Module>StronglyTypedIds.Catalog`; #26 added `GuidKind` and generated `New`. #15 (in flight) makes error kinds abstract bases: `NotFoundError`, `InvalidReferenceError`, `StateConflictError`, `RuleViolationError`, `InvalidError`, `ConcurrencyError`; specific errors carry domain identity, never field names.
- Owner decisions for value objects (2026-12-16): `Create` returns `Result<TSelf, DomainError-kind>`, `Validate` returns an error-kind instance; also native `IParsable<TSelf>` with a bool/out variant; validated at the edge by the generated JSON converter (400 naming the field) and by `TryParse` binding; usable outside the domain (contracts, API, messages); IDs and value objects share one catalog/visitor/converters ("share, but maybe rework"; a broader name than `IIdCatalog`, native naming); `TenantId` gets generated.
- Forces: minimal dependencies (ADR-0006), generators only for translations and strongly typed IDs (ADR-0012, ADR-0008; value objects extend that list), no reflection (ADR-0023), modules may become services (ADR-0001).

### Current dependencies (csproj `ProjectReference`, 2026-12-16)
|Package|Moderato references|Third party / framework|Level|Verdict|
|-|-|-|-|-|
|`Results`|-|-|0|ok|
|`Ids` (→ `StronglyTypedValues`)|-|in-box DI abstractions|0|ok (gets `Results` for `Create`)|
|`Ids.Generators`, `Localization.Generators`|- (Roslyn)|Roslyn|0 (companion)|ok|
|`Contracts`|-|-|0|ok|
|`Domain`|-|-|1|ok (no deps, but an aggregate base is not for contracts: level by role)|
|`Context`, `Modularity`|-|in-box abstractions|1 (foundations)|ok|
|`Localization`|`Results`|`Microsoft.Extensions.Localization.Abstractions`|1|ok|
|`MultiTenancy.Abstractions` · `MultiTenancy`|- · `.Abstractions`, `Context`|-|1|ok (`TenantId` moves to a level-0 `MultiTenancy.Primitives` that gets `StronglyTypedValues`, `Results` for the generated `TenantId`)|
|`Auditing.Abstractions` · `Auditing`|- · `.Abstractions`, `Context`|-|1|ok (record model moves to a level-0 `Auditing.Primitives`)|
|`Jobs.Abstractions` · `Jobs` · `Jobs.InMemory`|`Results` (`JobOutcome`, #22) · `.Abstractions`, `Context`, `MultiTenancy.Abstractions`, `Modularity`, `Ids`, `Results` · `Jobs`|-|1|ok|
|`Messaging.Abstractions` · `Messaging` · `Messaging.InProcess`|`Results`, `Domain`, `Contracts` · `.Abstractions`, `Context`, `Ids`, `Modularity` · `Messaging`|-|1|ok|
|`AspNetCore.Endpoints`|`Modularity`, `Ids`, `Contracts`|ASP.NET Core|2|ok|
|`AspNetCore.ProblemDetails` · `.Auditing` · `.MultiTenancy`|lower levels only (`Results`, `Localization`, `Auditing.Abstractions`, `Context`, `MultiTenancy`)|ASP.NET Core|2|ok|
|`AspNetCore.ETags` · `.OpenApi` · `.Idempotency` · `.Bff`|lower levels + `AspNetCore.Endpoints` (same family); `.Bff` also `AspNetCore.MultiTenancy`|ASP.NET Core (+ OpenApi, Scalar, JsonPatch, OIDC)|2|ok|
|`EntityFrameworkCore.Ids` · `.Concurrency` · `.MultiTenancy` · `.Outbox`|lower levels|EF Core|2|ok|
|`EntityFrameworkCore.Auditing`|`Auditing(.Abstractions)`, `Messaging`, `MultiTenancy.Abstractions`, **`Modules.Audit.Contracts`**|EF Core|2|**violation: upward** (uses `AuditRecordedIntegrationEvent`)|
|`EntityFrameworkCore.Idempotency`|**`AspNetCore.Idempotency`**, `Modularity`|EF Core SQL Server|2|**violation: sideways** (implements `IIdempotencyStore`)|
|`Http`|`Context`|Http.Resilience|2|ok|
|`Migrations` · `Modules.Audit.Migrations`|- · `Migrations`|FluentMigrator|2 · 3|ok (added with #119)|
|`ServiceDefaults`|`Context`, `Messaging`, `Jobs`|ASP.NET Core, OpenTelemetry|2|ok|
|`Jobs.Hangfire` · `Messaging.AzureServiceBus`|`Jobs` · `Messaging`|Hangfire · Service Bus|2|ok|
|`Testing` · `Testing.Architecture` · `Testing.Integration`|`Domain`, `Results`, `Contracts` · same + `Messaging.Abstractions` (`MessagingConventions`, #17) · `Contracts`, `Messaging`, `Jobs.InMemory`, + for the module host (#140) `Modularity`, `Auditing`, `MultiTenancy`, `Messaging.InProcess` and the host's level-2 integrations|xUnit, Testcontainers, ASP.NET Core testing|2|ok|
|`Modules.Audit.Contracts` · `Modules.Audit`|`Contracts`, `Auditing.Abstractions` · `.Contracts`, `Modularity`, `Messaging`, `EntityFrameworkCore.Outbox`, `AspNetCore.Endpoints`, `MultiTenancy.Abstractions`|ASP.NET Core, EF Core|3|ok|
|`Layer.*`|across levels|-|bundle|exempt (no code)|
|`Sdk`, `Analyzers(.CodeFixes)`, `Templates`|-|Roslyn|build tooling|exempt|

## Decision

### Owner decisions (2026-12-16)
- No metaphor names (atoms, molecules, …): packages are grouped by plain, numbered **package levels** that show reusability and dependency direction.
- Package `Moderato.Ids` → `Moderato.StronglyTypedValues`.
- `TenantId` stays in the multitenancy family, generated with `[ValueObject<string>]`, in a package that depends only on level 0 and is allowed in `Domain.Shared` and contracts, so apps without multitenancy never see it. First placed in `MultiTenancy.Abstractions`; the audience decision below moves it to `MultiTenancy.Primitives`.
- Audiences (answer to the question in "Audiences of the `.Abstractions` packages"): "I prefer splitting up. Abstractions is good for interfaces but .Primitives is also used a lot. Bring them together in the layer csproj, so an app installs the layer and is okay with dependencies. Optionally: naming so it is clear where the package belongs is also nice."
- Confirmed defaults (no objection): new `Moderato.Idempotency.Abstractions`; `Contracts` on level 0 and `Domain` on level 1; the trusted factory is named `From`; JSON through a generated `[JsonConverter]` attribute instead of registration.

### Package levels
|Level|Holds|May depend on|Who may use it|
|-|-|-|-|
|0|no dependencies beyond the BCL and in-box `Microsoft.Extensions.*.Abstractions`; types that travel (values, results, paging) and every family's `.Primitives`|other level-0 packages (acyclic: `Results` ← `StronglyTypedValues` ← `MultiTenancy.Primitives`; `Contracts` ← `Auditing.Primitives`)|every project: `Domain.Shared`, `Domain`, `Application.Contracts`, messages, API, clients (an opt-in family's `.Primitives` only in apps that use the family)|
|1|framework building blocks without third-party or host technology: the interfaces app code calls (`.Abstractions`), the runtime package with its adapter ports and default implementation, in-memory/in-process adapters; opt-in per feature|level 0; on level 1: own family, another family's `.Abstractions`, or a foundation (`Domain`, `Context`, `Modularity`, `Localization`)|`Domain` (`Moderato.Domain` only), `Application` (`.Abstractions`), hosts|
|2|integrations that bind a technology: ASP.NET Core, EF Core, a third-party library or service, a test framework|levels 0 and 1; on level 2: own family only (`AspNetCore.*` → `AspNetCore.Endpoints`)|`Api`, `Infrastructure.*`, hosts, tests|
|3|reusable business modules `Moderato.Modules.<Name>.*` (and, by the same rule, app modules)|levels 0–2; another module only through its contracts (ADR-0001, MOD0502)|hosts|

- Family = the name segment after `Moderato.` (`Jobs`, `Messaging`, `AspNetCore`, `EntityFrameworkCore`, `Testing`).
- Inside a family, by audience: `Moderato.<Family>.Primitives` (level 0: primitive and value types that travel), `Moderato.<Family>.Abstractions` (level 1: the interfaces app code calls; references its `.Primitives`), `Moderato.<Family>` (level 1: runtime, adapter ports, default implementation), `Moderato.<Family>.<Technology>` (adapter), `Moderato.<Technology>.<Family>` (integration, level 2). The suffix fixes the level: a `.Primitives` package is always level 0, an `.Abstractions` package always level 1. An app that does not use an opt-in family never references any of them.
- Outside the levels: build tooling (`Sdk`, `Analyzers`, `Templates`: no runtime references) and bundles (`Layer.*`: no code, bundle per module project layer). A Roslyn generator sits on the level of the types it generates against (`StronglyTypedValues.Generators`, `Localization.Generators` → level 0).
- Module project layers: `Domain.Shared` and `Application.Contracts` see level 0 (incl. `.Primitives`); `Domain` adds `Moderato.Domain` (the one other level-1 package allowed there, as MOD0504 already says); `Application` adds `.Abstractions` packages. This keeps ADR-0012 (Domain.Shared does not see `Moderato.Domain`).
- Level by role, not only by references: `Domain` has none but is level 1 (an aggregate base never goes into contracts); `Contracts` is level 0 (paging types travel; it has no dependency and is used in every contract).
- `src/web`: same levels, same rule over `package.json` dependencies and peers. Level 0: `ui-contracts`. Level 1: `api`, `i18n`, `ui-<topic>-contracts` of a UI module (ADR-0060). Level 2: `ui-tailwind` (react-aria), `ui-<topic>` (the libraries of a UI module), `shell` (router, query, forms). Level 3: `module-<module>`, the frontend of a framework module (ADR-0012). Tooling: `tsconfig`, `eslint-config`, `size-budget`, `generators`. No violations today.

### Enforcement
- The level table has one home: `scripts/lib/packages.mjs` (replaces `CORE`/`APPLICATION`/`EDGES`; solution folders follow the levels: `/Build/`, `/Level0/`, `/Level1/`, `/Level2/`, `/Modules/`, `/Testing/` (level 2, kept as its own folder to find), `/Layers/`, `/Templates/`). `new-package.mjs` refuses a package without a level.
- A script test (`scripts/tests/package-levels.test.mjs`, run by CI with the other script tests) reads every package csproj under `src/dotnet` and every `@moderato-dev/*` `package.json` and fails on a dependency on a higher level, a same-level dependency that breaks the rule above, a `.Primitives` package not on level 0 or an `.Abstractions` package not on level 1, or a package without a level; each message names both packages and the rule. Not in `Moderato.Testing.Architecture`: that package checks apps, this is a rule of the framework repository.
- Apps keep their module layering rules (`ModuleConventions`, MOD05xx), but the allowed-package lists come from the level table: `BclOnlyReferences` (`Moderato.Analyzers/Architecture/BclOnlyReferences.cs`, MOD0503/MOD0504) and `ModuleConventions.References` (`BclOnlyNames`) hard-code `Moderato.Results`, `Moderato.Ids`, `Moderato.Domain`, `Moderato.Contracts` and the two bundles. They cannot read the script at run time, so both lists accept the suffix `Moderato.*.Primitives` as a pattern (a new family's primitives need no list change) and name the other level-0 packages, `Moderato.Domain` and the bundles `Layer.Domain.Shared`/`Layer.Domain`/`Layer.Contracts` explicitly; the level test asserts that the explicit names equal "level 0 without `.Primitives` + `Moderato.Domain` + those bundles", so a new level-0 package fails the test until both lists have it.

### Audiences of the `.Abstractions` packages
Owner, 2026-12-16: "Is everything in the abstractions for the same audience? Will they use things together, or is it multiple things in one?" Text search over `src/dotnet`, `tests/Banking`, `samples/Ticketing/src`, `templates`, `claude/plugins` (type names and `ProjectReference`s; test projects counted apart). `Layer.Application` bundles all four packages into every module's `Application` project, so whatever they hold is part of the app's surface.

|Package · group|Types|Used by (outside the package's own tests)|App layer|
|-|-|-|-|
|**MultiTenancy** · one group|`TenantId`, `ITenantContext` (+ `IsHostScope`/`RequiredTenantId`), `ITenantCatalog`, `TenantInfo`|`MultiTenancy` (implements both interfaces), `AspNetCore.MultiTenancy`, `EntityFrameworkCore.MultiTenancy`/`.Auditing`, `AspNetCore.Idempotency`, `Jobs` (per-tenant recurring), `Modules.Audit(.Contracts)`; apps: `Infrastructure.Database` (Banking, Ticketing, template), `Ticketing.Host` (seeding over `ITenantCatalog`), `Payments.Infrastructure.FakePsp`|Infrastructure, Host; contracts (`TenantId`)|
|**Jobs** · app API|`IJob<TArgs>`, `JobContext`, `IJobScheduler` (+ extensions), `JobOptions`, `JobRetryPolicy`, `PermanentJobFailureException`|`Jobs` (implements); apps: `Application` (Banking, Ticketing), one Banking `Infrastructure.Database` job|Application|
|Jobs · app declarations|`JobSchedule`, `RecurringScope`|apps: `Module` (`AddRecurring`); `Jobs`, `Jobs.Hangfire`|Module|
|Jobs · runtime port|`IRecurringJobs`|`Jobs` only (implements it and calls it at host start; its doc: app code does not call it)|-|
|Jobs · adapter ports|-|already in `Moderato.Jobs`: `IJobBackend`, `IRecurringJobBackend` (`Jobs.Hangfire`, `Jobs.InMemory` reference `Moderato.Jobs` only)|-|
|**Auditing** · app API|`AuditLevel`, `IAuditScopeFactory`, `IAuditScope`, `AuditValue`|apps: `Module` (`AddAuditPolicy(..., AuditLevel.Full)`: Banking, Ticketing, template), `Api` (`.Audited(...)` parameters; `AuditValue` through implicit conversions), handlers (`IAuditScopeFactory.Begin`, skill only); `Auditing`, `AspNetCore.Auditing`|Module, Api, Application|
|Auditing · record model (travels)|`AuditRecord`, `AuditFieldChange`, `AuditAction`, `AuditValueKind`, `AuditScopeId` (+ `AuditValue`); the wire contract joins (What moves)|`EntityFrameworkCore.Auditing` (produces), `Modules.Audit.Contracts` (consumes); no app project|-|
|Auditing · runtime ports|`IAuditContext`, `IAuditPolicy`, `AuditFieldMode`, `IAuditRecordSink`|`Auditing` (implements the first two), `EntityFrameworkCore.Auditing` (reads them; only implementer and caller of the sink), `AspNetCore.Auditing` (one `IAuditPolicy.GetLevel` call); no app project|-|
|**Messaging** · app API|`IOutbox` (+ `Publish` extension), `IDomainEventHandler<T>`, `IIntegrationEventHandler<T>`, `MessageContext`, `MessageOutcome`, `MessageOutcomeKind` (`MessageOutcome.Kind`), `IDomainEventDispatcher`|apps: `Application` (handlers, outbox), `Infrastructure.Database` (repositories: `IOutbox`, `IDomainEventDispatcher`); `Messaging`, `EntityFrameworkCore.Auditing`, `Modules.Audit`, `Analyzers` (by name)|Application, Infrastructure|
|Messaging · transport adapter ports|`IMessageTransport`, `SendFailure`, `IMessagePump`, `DeliveryResult`, `DeliveryStatus`, `MessageEnvelope`|`Messaging.InProcess`, `Messaging.AzureServiceBus`, `Messaging`; app flow tests call `IMessagePump.DeliverAsync` (through `Testing.Integration`, which references `Moderato.Messaging`)|tests only|
|Messaging · store adapter ports|`IOutboxStore`, `OutboxMessage`, `OutboxBacklog`, `IInboxStore`, `IOutboxSignal`|`EntityFrameworkCore.Outbox`, `Messaging.InProcess` (in-memory stores), `Messaging`|-|
|Messaging · runtime model|`IMessagingRegistry`, `MessagePublication`, `MessageSubscription`, `DomainEventHandlerRegistration`|`Messaging` (implements), both transports; the app template's Service Bus convention test (host level)|tests only|

Co-usage:
- **MultiTenancy**: one thing. Every consumer uses `TenantId` with `ITenantContext` or `ITenantCatalog`; `TenantInfo` only comes back from the catalog. Small (41 API lines); only `TenantId` travels into contracts and messages.
- **Jobs**: one thing. Apps use the API and the declarations together (a job, its scheduling, its schedule in the module); the adapter ports already live in the runtime package. Only `IRecurringJobs` has no app consumer.
- **Auditing**: three things. App code touches 4 types; the record model is a producer ↔ audit-module contract (types that travel, no app code); the runtime ports are used only by packages that reference, or may reference, `Moderato.Auditing`.
- **Messaging**: two things in one. 162 of 212 public API lines are adapter ports and runtime model; no app production project uses any of them, and every package that does (`Messaging.InProcess`, `Messaging.AzureServiceBus`, `EntityFrameworkCore.Outbox`, `Testing.Integration`) already references `Moderato.Messaging`. ADR-0019 put these ports in `.Abstractions`, ADR-0020 put the jobs adapter ports in the runtime: the two families disagree today.

Native precedent (verified on learn.microsoft.com, 2026-12-16):
- `Microsoft.Extensions.Logging.Abstractions` holds `ILogger` (callers) and `ILoggerProvider` (providers); `Configuration.Abstractions` holds `IConfiguration` and `IConfigurationProvider`; `Caching.Abstractions` holds `IMemoryCache`, `IDistributedCache` and the abstract `HybridCache` (implementation in `Microsoft.Extensions.Caching.Hybrid`). Callers and providers share one package there because a third-party provider (Serilog, a Redis cache) implements the port **without** referencing the default implementation.
- Split precedent: the HTTP feature interfaces (`IHttpRequestFeature`, implemented by Kestrel, HTTP.sys, IIS) live apart from `HttpContext`; in .NET 6 the feature collection moved to `Microsoft.Extensions.Features` to share it more broadly. That split follows a dependency need (servers below `HttpContext`), not audience alone.
- Here: no Moderato adapter implements a port without the runtime (every transport, store and job backend references `Moderato.Messaging`/`Moderato.Jobs` for the relay, pump or registry). The native reason to keep provider ports in `.Abstractions` does not apply; the Jobs pattern costs nothing and shrinks the app surface.

Weighing:
- Package count (ADR-0006): moving ports into the existing runtime package adds none; a port package per family (`Moderato.Messaging.Transport`-style) adds up to three with no consumer that needs it.
- AI token surface: the `Moderato.Messaging.Abstractions` package doc lists 14 ports for app and adapter authors together; after the move the app-facing doc keeps 5 and the adapter rows move to `Moderato.Messaging`. `Layer.Application` no longer offers `IOutboxStore` or `IMessageTransport` to handler code.
- Versioning: adapter ports (`IOutboxStore.LeaseBatchAsync`, `IMessageTransport.SendAsync`) change with the runtime; there they stop showing up in the API diff of the package every `Application` project references. Lockstep versioning (ADR-0007) keeps one version either way.
- Levels: the `.Primitives` packages are level 0 (they depend only on `StronglyTypedValues`, `Results`, `Contracts`); `.Abstractions` and runtime packages stay level 1. `AspNetCore.Auditing` gains a reference to `Moderato.Auditing` (level 2 → 1, allowed).
- Package count: two new packages (`MultiTenancy.Primitives`, `Auditing.Primitives`); the ports move into existing runtime packages. The owner accepts the two for audiences that a package name shows.

Decision (owner, 2026-12-16: "I prefer splitting up"): per family, by audience.

|Family|`.Primitives` (level 0: types that travel)|`.Abstractions` (level 1: what app code calls)|Runtime package (level 1: adapter and runtime ports)|
|-|-|-|-|
|`MultiTenancy`|`TenantId` (+ `InvalidTenantIdError`)|`ITenantContext` (+ `IsHostScope`/`RequiredTenantId`), `ITenantCatalog`, `TenantInfo` (only returned by the catalog, never in a contract)|-|
|`Auditing`|`AuditLevel`, `AuditValue`, `AuditValueKind`, `AuditRecord`, `AuditFieldChange`, `AuditAction`, `AuditScopeId`; the wire contract `AuditRecordedIntegrationEvent`, `AuditWireValue` (What moves)|`IAuditScopeFactory`, `IAuditScope`|`IAuditContext`, `IAuditPolicy`, `AuditFieldMode`, `IAuditRecordSink` → `Moderato.Auditing`|
|`Jobs`|none: `JobSchedule`, `CronExpression`, `RecurringScope`, `JobOptions`, `JobRetryPolicy` are used in `Module` and `Application`, never in `Domain.Shared`, contracts or messages (job arguments are app records)|`IJob<TArgs>`, `JobContext`, `IJobScheduler` (+ extensions), `JobOptions`, `JobRetryPolicy`, `PermanentJobFailureException`, `JobSchedule`, `CronExpression`, `RecurringScope`|`IRecurringJobs` → `Moderato.Jobs`, next to `IJobBackend`/`IRecurringJobBackend`|
|`Messaging`|none: what travels already lives elsewhere (`IIntegrationEvent` in `Moderato.Contracts`, domain events in `Moderato.Domain`); `MessageOutcome` is a handler's return value in `Application`, never in a contract|`IOutbox` (+ `Publish`), `IDomainEventHandler<T>`, `IIntegrationEventHandler<T>`, `MessageContext`, `MessageOutcome`, `MessageOutcomeKind`, `IDomainEventDispatcher`|the 15 transport/store ports and registry types → `Moderato.Messaging`, namespace `Moderato.Messaging` (amends ADR-0019 to the ADR-0020 rule)|
|`Idempotency` (new)|none (`IdempotencyKey` is an HTTP header value, not a contract member)|`Idempotency.Abstractions` holds the store port: its adapter (`EntityFrameworkCore.Idempotency`) must exist without the runtime (`AspNetCore.Idempotency`, level 2), the one case for an own port package|-|

- `AuditLevel` sits in `.Primitives`: a primitive of the family that the record model refers to; `Module` code (`AddAuditPolicy`) gets it through `.Abstractions`, which references `.Primitives`. No app contract uses audit types; `Modules.Audit.Contracts` references `Auditing.Primitives` directly.
- Rule for every family (into the `packages` overview and the `new-package` guidance): `.Primitives` = primitive and value types of the family that `Domain.Shared`, contracts or messages use (created only when the family has such a type); `.Abstractions` = the interfaces app code calls or implements; ports that only adapters implement live in the family's runtime package. An own port package only when an adapter must exist without the runtime.

#### Layer packages bundle per project layer
A module project references one `Moderato.Layer.<ProjectLayer>` package and gets every framework package its layer may use; `.Abstractions` reference their `.Primitives`, so higher layers get the primitives transitively.

|Layer package|For project|References (after this ADR)|
|-|-|-|
|`Layer.Domain.Shared` (new)|`<M>.Domain.Shared`|`Results`, `StronglyTypedValues` (+ `.Generators`), `Localization.Generators`; opt-in `.Primitives`. Today the template lists these four packages by hand because `Layer.Domain` brings `Moderato.Domain` (MOD0504)|
|`Layer.Domain`|`<M>.Domain`|the `Layer.Domain.Shared` set + `Moderato.Domain`|
|`Layer.Contracts`|`<M>.Application.Contracts`, message contracts|`Results`, `StronglyTypedValues` (+ `.Generators`), `Contracts`; opt-in `.Primitives`|
|`Layer.Application`|`<M>.Application`|`Results`, `Context`, `Localization`, `Auditing.Abstractions`, `Jobs.Abstractions`, `Messaging.Abstractions`; opt-in `MultiTenancy.Abstractions`|
|`Layer.Api`, `Layer.Infrastructure.EfCore`, `Layer.Host`|`<M>.Api`, `<M>.Infrastructure.Database`, host|as today; the multitenancy packages (`AspNetCore.MultiTenancy`, `EntityFrameworkCore.MultiTenancy`, `MultiTenancy`) become opt-in|

- `Auditing.Primitives` is in no layer package directly: no app contract uses it; `Layer.Application` brings it through `Auditing.Abstractions`.
- The `<M>.Module` project has no layer package (the template lists `Modularity`, `Messaging`, `Jobs`, `Auditing`, `Localization`); out of scope here (owner question below).

#### Opt-in families: one MSBuild property
Today every layer package bundles multitenancy, so every app references `TenantId` whether it is multi-tenant or not. NuGet dependencies are static: a layer package cannot leave a dependency out per app, and a package's `buildTransitive` targets are imported only after restore, too late to add a `PackageReference`.

|Option|Cost|
|-|-|
|**MSBuild property `ModeratoMultiTenancy` (recommended)**: set once in the app's `Directory.Build.props`; `Moderato.Sdk` (an MSBuild project SDK, resolved before restore) adds the family package that matches the layer package the project references: `.Primitives` next to `Layer.Domain.Shared`/`Layer.Domain`/`Layer.Contracts`, `.Abstractions` next to `Layer.Application`, `AspNetCore.MultiTenancy`, `EntityFrameworkCore.MultiTenancy`, `MultiTenancy` next to `Layer.Api`, `Layer.Infrastructure.EfCore`, `Layer.Host`|one switch per app, no package to forget per project; native precedent `UseWPF`/`UseWindowsForms` in `Microsoft.NET.Sdk` (a property adds references); logic lives in `Sdk.targets` and `Moderato.Sdk.md`|
|Add-on layer packages (`Moderato.Layer.Domain.Shared.MultiTenancy`, …)|up to six packages; every project needs a second reference, and a forgotten one fails far from the cause|
|Multitenancy in every layer package (today)|every app sees `TenantId`, `ITenantContext`; contradicts the owner's `TenantId` decision|

- `ModeratoMultiTenancy` adds nothing to a `Layer.Module` project: it gets the family through its `<M>.Api` and `<M>.Infrastructure` references (`Layer.Api`, `Layer.Infrastructure.EfCore`).
- Default `false` in the SDK; the app template sets `true` (its module template is multi-tenant today). A framework module that needs tenancy (`Modules.Audit`) references `MultiTenancy.Abstractions` itself, so an app that installs it gets the family transitively.
- The same property pattern serves a later opt-in family (`Moderato<Family>`); `Auditing`, `Jobs`, `Messaging` stay in the layer packages (every module uses them).

#### Naming: where a package belongs
- Keep family-first names `Moderato.<Family>.Primitives` / `.Abstractions` / `Moderato.<Family>` / `Moderato.<Family>.<Technology>`: the `Microsoft.Extensions.Logging(.Abstractions, .Console)` pattern, and `Microsoft.Extensions.Primitives` (`StringValues`, `StringSegment`) is the native name for low-level shared types. A family's packages sort together in NuGet, the IDE and the solution.
- The suffix says the project layer: `.Primitives` → `Domain.Shared` and up (level 0); `.Abstractions` → `Application` and up (level 1); no suffix → `Module` and host; a technology segment → `Api`, `Infrastructure.*`, host (level 2). This mapping goes into the `packages` skill overview, and each package's `<Description>` starts with the project layer it is for ("For Domain.Shared, contracts and messages: …").
- Layer packages are named after the module project suffix they serve: `Layer.Domain.Shared` (new), `Layer.Module` (new: the `<M>.Module` project referenced five packages by hand), `Layer.Domain`, `Layer.Application`, `Layer.Api`. Kept as they are: `Layer.Contracts` (also serves message contracts), `Layer.Infrastructure.EfCore` (names the store technology), `Layer.Host`, `Layer.Testing`.
- Solution folders by level (Enforcement). Rejected: layer-first names (`Moderato.Domain.MultiTenancy`: splits a family across the alphabet, clashes with `Moderato.Domain`), the level in the name (`Moderato.L0.*`: not native, no reader knows it).

Open questions for the owner (before acceptance):
- Should `dotnet new moderato-app` offer a single-tenant switch (sets `ModeratoMultiTenancy` to `false` and leaves out the tenant code in the module template)? Recommended: yes, once the property exists; until then the template stays multi-tenant.

### What moves
|Move|Why|Break|
|-|-|-|
|`AuditRecordedIntegrationEvent`, `AuditWireValue` → new `Moderato.Auditing.Primitives` (level 0)|The framework produces the audit wire format in every module (ADR-0004); the audit module consumes it. `Modules.Audit.Contracts` keeps the query, list item and permissions|namespace change (`!`, upgrade guide)|
|`IIdempotencyStore`, `IdempotencyKey`, `IdempotencyRequest`, `IdempotentResponse`, `IdempotencyClaim` → new `Moderato.Idempotency.Abstractions` (level 1)|The store port is not HTTP; EF implements it without ASP.NET Core; jobs and message handlers can reuse it later|namespace change; new package (owner-confirmed, no third-party dependency)|
|`Moderato.Ids` → `Moderato.StronglyTypedValues` (+ `.Generators`, `EntityFrameworkCore.Ids` → `EntityFrameworkCore.StronglyTypedValues`)|IDs and value objects share the package (below)|package and namespace rename|
|`Localization` and `Modularity` rows in the overview|Overview groups = levels|docs only|
|`BclOnlyReferences` (MOD0503/MOD0504) and `ModuleConventions` allowed lists: `Moderato.Ids` → `Moderato.StronglyTypedValues`, accept `Moderato.*.Primitives`, add `Moderato.Layer.Domain.Shared`|Package rename; `.Primitives` are level 0; lists checked against the level table|a multi-tenant module's `Domain.Shared`/contracts may reference `MultiTenancy.Primitives`|
|`TenantId` → new `Moderato.MultiTenancy.Primitives` (level 0; references `StronglyTypedValues`, `Results` + the generator); `MultiTenancy.Abstractions` references it|Generated `TenantId` (`Create` → `Result`); the type travels, the interfaces do not|namespace `Moderato.MultiTenancy.Primitives`; `TenantId` constructor (below)|
|`AuditLevel`, `AuditValue`, `AuditValueKind`, `AuditRecord`, `AuditFieldChange`, `AuditAction`, `AuditScopeId` → `Moderato.Auditing.Primitives` (references `Contracts`); `Auditing.Abstractions` keeps `IAuditScopeFactory`, `IAuditScope` and references it|Record model and wire contract travel between producers and the audit module|namespace change for module code (`AuditLevel.Full` in `AddAuditPolicy`) and `Modules.Audit.Contracts`|
|`IMessageTransport`, `SendFailure`, `IMessagePump`, `DeliveryResult`, `DeliveryStatus`, `MessageEnvelope`, `IOutboxStore`, `OutboxMessage`, `OutboxBacklog`, `IInboxStore`, `IOutboxSignal`, `IMessagingRegistry`, `MessagePublication`, `MessageSubscription`, `DomainEventHandlerRegistration` → `Moderato.Messaging` (namespace `Moderato.Messaging`)|Adapter ports and runtime model; no app production project uses them; every user already references `Moderato.Messaging`|namespace change for adapters, the template's Service Bus convention test and flow tests (`IMessagePump`)|
|`IAuditContext`, `IAuditPolicy`, `AuditFieldMode`, `IAuditRecordSink` → `Moderato.Auditing`|Runtime ports between `Auditing`, `EntityFrameworkCore.Auditing`, `AspNetCore.Auditing`|namespace change; `AspNetCore.Auditing` references `Moderato.Auditing`|
|`IRecurringJobs` → `Moderato.Jobs`|Called only by the runtime at host start, next to `IJobBackend`/`IRecurringJobBackend`|namespace change (no app user)|
|New `Moderato.Layer.Domain.Shared`; `Layer.Domain` = its set + `Moderato.Domain`; `Layer.Contracts` adds `StronglyTypedValues.Generators`; the module template's `Domain.Shared` and `Application.Contracts` reference `Layer.Domain.Shared`/`Layer.Contracts` instead of single packages|One layer package per module project|template change (`template-smoke`)|
|Multitenancy packages out of `Layer.Application`, `Layer.Api`, `Layer.Infrastructure.EfCore`, `Layer.Host`; `Moderato.Sdk` adds them (and `MultiTenancy.Primitives` next to `Layer.Domain.Shared`/`Layer.Domain`/`Layer.Contracts`) when `ModeratoMultiTenancy` is `true`; the app template sets it|Opt-in family without per-project references|apps that use tenancy set the property (upgrade guide); `Moderato.Sdk.md`, `sdk.test.mjs`|

### Value objects (#27)
```csharp
// Domain.Shared: usable in Domain, contracts, API, messages.
[ValueObject<string>]
public readonly partial record struct EmailAddress
{
    private static InvalidEmailAddressError? Validate(string value) =>
        value.Length <= 254 && value.Contains('@') ? null : new InvalidEmailAddressError();
}
public sealed record InvalidEmailAddressError() : InvalidError("email-address.invalid");
```
- Declared as `[ValueObject<TValue>] readonly partial record struct X;` with `TValue` one of `string`, `int`, `long`, `decimal`, `Guid`, `DateOnly` (others later); the analyzer allows only that shape and rejects a positional parameter list, an own constructor or a settable `Value`. Not positional on purpose: a positional record struct has a public constructor and `with` sets `Value`, both bypassing `Validate` (today's `TenantId` avoids it with a private field for the same reason). The generator writes the private field, the private constructor and `public TValue Value { get; }`; `with { }` compiles but cannot change `Value`. IDs stay positional: they have no validation. Multi-field values (`Amount` + currency, an address) stay hand-written records; they are not in the catalog.
- The author writes `private static TError? Validate(TValue value)`; `TError` is a specific record deriving from an error kind (#15), usually `InvalidError` (analyzer: must derive from `DomainError`; info when not `InvalidError`). Normalization (trim, lower-case) is a second optional hook `private static TValue Normalize(TValue value)`, run before `Validate`.
- Generated: `public static Result<TSelf, TError> Create(TValue value)`; `IParsable<TSelf>` + `ISpanParsable<TSelf>` (invariant culture; `TryParse(string?, IFormatProvider?, out TSelf)` is the bool/out variant and what minimal APIs bind for route, query and header values; `Parse` throws `FormatException`); `static TSelf From(TValue value)` (trusted: storage, generic code; no validation, same as `IId.From`); `ToString()` = raw value; catalog entry. A member the author writes is never generated (#27).
- `default`: same as string IDs and today's `TenantId`: `Value` is `string.Empty` for `string` (the type's default for others), `ToString()` the same, generated `IsDefault` is true; `Create` never returns it when `Validate` rejects the empty value. The JSON converter never sees an absent property (System.Text.Json does not call a converter for a missing member, it leaves `default`), so contract members of a value-object type are required: the API, message and job serializers set `RespectRequiredConstructorParameters` and `RespectNullableAnnotations` (positional contract records, .NET 9+), properties use `required`, and an analyzer flags a non-nullable value-object property of a contract that is neither a constructor parameter nor `required`. Optional = `EmailAddress?`.
- Edges validate, the domain receives valid values:
  - JSON (API bodies, messages, job arguments): the converter calls `Create`; failure throws a `JsonException` carrying the `DomainError`; `Moderato.AspNetCore.ProblemDetails` turns it into a 400 validation problem whose `errors` key is the JSON path (`$.buyer.email` → `buyer.email`) and whose message is the error's translation (the error itself never names the field, #15). A message or job with an invalid value fails as poison (ADR-0019, ADR-0020). System.Text.Json stops at the first failure, so a 400 names one invalid field, not all of them (accepted: value objects guard format, not form UX; the frontend validates fields from the OpenAPI constraints).
  - Route, query, header: `TryParse` false → 400; the edge names the parameter in the problem (ASP.NET Core's default 400 has no body: `ProblemDetails` covers it). `TryParse` has no error out-parameter, so the specific error's message is lost there: the problem says "invalid value for `email`". Accepted for route/query/header values; an endpoint that needs the specific message binds the raw `string` and calls `Create` (an endpoint filter using `TryCreate` only if Ticketing shows the need).
  - Database: `From`, no validation (stored data was valid when written; a rule change is a data migration). LINQ over a converted member (`c.Email.Value.StartsWith(...)`) does not translate (EF Core sees the converted column, not `Value`): compare whole values (`c.Email == email`) or map a separate column; this goes into the `dotnet-backend` data-access reference.
  - OpenAPI: the primitive schema; a value object may add `pattern`/`maxLength` through optional constants the author declares (`public const int MaxLength`, `public const string Pattern`), read by the schema transformer.
- `TenantId` becomes `[ValueObject<string>] readonly partial record struct TenantId;` with `Validate` → `InvalidTenantIdError : InvalidError`, and moves to `Moderato.MultiTenancy.Primitives` (level 0, above): tenancy is opt-in, so only multi-tenant apps reference it, and their `Domain`, `Domain.Shared`, contracts and messages may carry it. `new TenantId("x")` no longer exists: callers use `Create`, `TryParse` or `From` (breaking, upgrade guide). `AddMultiTenancy` registers the catalog that holds it.
- Banking's `CustomerName` (snippet `customer-name`) moves to the generator; `FromStorage` on value objects becomes `From` (aggregates keep `FromStorage`).

### One catalog for IDs and value objects
- Umbrella term **strongly typed value**: a `readonly partial record struct` wrapping one primitive, generated from `[StronglyTypedId]` or `[ValueObject]`.
- `IStronglyTypedValue<TSelf, TValue> : IEquatable<TSelf>, ISpanParsable<TSelf>` with `TValue Value` and `static abstract TSelf From(TValue)`. `IId<TSelf, TValue>` and `IValueObject<TSelf, TValue>` derive from it; `IValueObject` adds `static abstract bool TryCreate(TValue value, out TSelf result, out DomainError? error)` so generic converters validate without knowing `TError` (the public `Create` keeps the specific type).
- Catalog `IStronglyTypedValueCatalog`, generated as `<Module>StronglyTypedValues.Catalog` (one per assembly, ordered by full type name); visitor `IStronglyTypedValueVisitor` with `VisitId<TId, TValue>()` and `VisitValueObject<TValueObject, TValue>()`: each layer treats them apart where it matters (EF value generation and `New` only for IDs; JSON validation only for value objects) and shares the rest through generic helpers. Registration `services.AddStronglyTypedValues(BankingStronglyTypedValues.Catalog)`.
- Attributes stay specific (`[StronglyTypedId]`, `[ValueObject]`): the kind is visible at the declaration; the shared word appears only where both meet (interface, catalog, registration). This keeps #25's "same words for method, catalog and attribute" per kind and replaces its catalog name before a release ships it.
- Where things live: attributes, interfaces, catalog/visitor, `GuidKind`, `SqlServerSequentialGuid` and the System.Text.Json converter base class in `Moderato.StronglyTypedValues` (level 0; depends on `Results`); the generator in `Moderato.StronglyTypedValues.Generators` (level-0 companion, in `Layer.Domain` and added to `Layer.Contracts`); EF converters in `Moderato.EntityFrameworkCore.StronglyTypedValues`; OpenAPI in `Moderato.AspNetCore.OpenApi`.
- JSON: the generator puts `[JsonConverter(typeof(EmailAddressJsonConverter))]` on each type (a generated closed subclass of `StronglyTypedValueJsonConverter<TSelf, TValue>`, also for IDs) instead of registration from the catalog: System.Text.Json honours the attribute with reflection and in source-generated contexts (AOT-safe, parameterless converter), and every serializer gets it without wiring: ASP.NET Core, `JobSerializer` and `MessageSerializer` (which today each call `Converters.AddStronglyTypedIds(catalog)`), test clients and other consumers of a contracts assembly. Dictionary keys use the converter's `ReadAsPropertyName`/`WriteAsPropertyName`. The catalog stays for EF Core converters and OpenAPI schemas; the JSON registration goes away.

### Package name
`Moderato.StronglyTypedValues` (owner decision): same word as interface, catalog and registration; unambiguous. Considered: `Moderato.ValueObjects` ("value object" in the glossary and skills means validated and includes multi-field records outside the catalog; IDs never validate, #25), `Moderato.Values` / `Moderato.Primitives` (ambiguous), keeping `Moderato.Ids` (wrong once value objects live there).

### Static error shortcuts (`CommonErrors.NotFound(...)`)
- Evaluated: a shortcut must return a concrete type. A shared `NotFound(string entity, object id)` record would (1) collapse `OrderNotFoundError | OrderNotPendingError` unions into one framework type, so exhaustive switches (ADR-0002, MOD analyzers) lose their cases; (2) share one translation key and lose typed placeholders (`Localization.Generators` reads the record's properties); (3) carry `object` instead of `OrderId`. Generic `NotFoundError<TId>` keeps typing but still shares one code across modules and hides which use case can fail how.
- Decision: no shortcuts. Explicitness comes from the specific record, one line in `Domain.Shared`: `public sealed record OrderNotFoundError(OrderId Id) : NotFoundError("orders.not-found");`. The feature template and `new-feature` keep generating it. Framework-owned concrete errors stay where the failure is truly generic (`ConcurrencyConflictError`, `StaleVersionError`).

## Rejected
|Alternative|Why|
|-|-|
|Keep ADR-0012's implicit "dependencies of their layer"|Not testable; groups already disagree between overview and script|
|Metaphor names for the levels (atoms, molecules, …; first draft)|Owner: the comparison only illustrated reusability; plain numbered levels say the same without a term to learn|
|Name the levels "layers"|Clashes with module project layers and `Moderato.Layer.*`|
|Level only by references (`Domain` on level 0)|Would admit aggregates into contracts|
|Architecture test in `Moderato.Testing.Architecture` or NetArchTest/ArchUnitNET|Apps don't need the framework's own graph; csproj/package.json are enough; ADR-0012 defers external libraries|
|`Modules.*.Contracts` on level 1 (to allow `EntityFrameworkCore.Auditing`)|Splits a module across levels; the audit wire format is the framework's own|
|Keep `IIdempotencyStore` in `AspNetCore.Idempotency` and allow the sideways reference|EF integration would load ASP.NET Core; exception list grows|
|Vogen for value objects|`From` throws, no `Result`, own exception and validation types; would not share our catalog/visitor (same reasons as ADR-0023)|
|Value objects with a public validating constructor (today's `TenantId`)|Exceptions for expected failures (ADR-0002); no `Result` to switch on|
|Positional value objects (`record struct X(string Value)`) like IDs|Public constructor and `with { Value = … }` bypass `Validate`|
|JSON converters registered from the catalog (today's IDs)|Three registration points (ASP.NET Core, jobs, messages) plus every client; the attribute needs none and is AOT-safe|
|`TenantId` in `Moderato.Contracts` (level 0; first draft)|Every app would see a multitenancy concept it does not use (owner)|
|`TenantId` in `Moderato.StronglyTypedValues`|A tenancy concept in a generic package|
|`TenantId` in `MultiTenancy.Abstractions` as a level-1 "contract-safe package" (earlier draft)|Mixes audiences: contracts would see `ITenantContext`, `ITenantCatalog`; needs an extra term and a level exception (owner: split)|
|A `.Primitives` package for every family|Empty or near-empty packages for `Messaging`, `Jobs`, `Idempotency`, whose types never travel into contracts|
|Separate catalogs for IDs and value objects|Every layer registers and walks two; the owner asked to share|
|`CommonErrors` static shortcuts|See above|
|Adapter ports stay in `.Abstractions` (today's messaging; `Logging.Abstractions` style)|The native reason (providers without the default implementation) does not hold: every Moderato adapter references the runtime; costs app surface and tokens|
|Own port package per family (`Moderato.Messaging.Transport`, …)|Up to three packages with no consumer that needs them (ADR-0006)|
|Add-on layer packages per project layer for multitenancy|Up to six packages and a second reference per project (Opt-in families)|
|Multitenancy in every layer package (today)|Every app sees tenancy types|

## Consequences
- A new package gets a level at creation; a wrong reference fails a fast script test with a message naming the rule.
- Breaking (pre-1.0, `!` + upgrade guide): `Moderato.Ids` rename, catalog and registration names (right after #25/#26, before a release ships them), `TenantId` constructor and its move to `MultiTenancy.Primitives`, audit record model and wire contract to `Auditing.Primitives`, idempotency store namespace, adapter/runtime ports out of `.Abstractions`, multitenancy out of the layer packages (`ModeratoMultiTenancy`), ID JSON registration (`Converters.AddStronglyTypedIds`) replaced by the generated attribute.
- Generators now cover translations, strongly typed IDs and value objects: ADR-0012's list grows by one.
- MOD0503/MOD0504 and `ModuleConventions` admit every `Moderato.*.Primitives` (level 0) in `Domain.Shared`, `Domain` and contracts; the term "contract-safe package" is gone.
- Every module project references one layer package; an app without multitenancy references none of its packages.
- To do after acceptance (issues): level table + test (`scripts/lib/packages.mjs`, `package-levels.test.mjs`), overview regrouping; `Idempotency.Abstractions`; `MultiTenancy.Primitives` and `Auditing.Primitives` (type moves, audit wire contract); adapter/runtime ports into `Moderato.Messaging`/`Moderato.Auditing`/`Moderato.Jobs` (package docs: app-facing rows stay in `.Abstractions`); `Layer.Domain.Shared` + template references; `ModeratoMultiTenancy` in `Moderato.Sdk` (+ `Moderato.Sdk.md`, `sdk.test.mjs`, app template); package `<Description>` per project layer; package rename + catalog rework (#25 follow-up); #27 generator; generated `TenantId` + allowed lists (`.Primitives` pattern); Banking `CustomerName` snippet; serializer options (`RespectRequiredConstructorParameters`) + required-member analyzer; skills (`packages`, `dotnet-backend` domain modelling and data access: no LINQ over `.Value`), glossary.
