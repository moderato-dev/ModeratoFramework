# ADR-0042: Package dependency levels, generated value objects, no error shortcuts

Proposed · framework · 2026-12-16

Amends ADR-0012 (package structure), ADR-0019 (where the messaging adapter ports live) and ADR-0023 (typed IDs) when accepted. Settles #27.

## In short
- **Four package levels by reusability**, each package on exactly one: **level 0** (no dependencies beyond the BCL and other level-0 packages: reusable in every project of every app, incl. `Domain.Shared`, contracts, messages: `Results`, `StronglyTypedValues` + its generator, `Contracts`), **level 1** (framework building blocks without third-party or host technology: `Domain`, `Context`, `Modularity`, `Localization`, `MultiTenancy`, `Auditing`, `Idempotency`, `Jobs`, `Messaging` and their in-memory adapters), **level 2** (integrations that bind a technology: `AspNetCore.*`, `EntityFrameworkCore.*`, `Http`, `ServiceDefaults`, `Jobs.Hangfire`, `Messaging.AzureServiceBus`, `Testing.*`), **level 3** (reusable business modules `Modules.*`). Build tooling (`Sdk`, `Analyzers`, `Templates`) and bundles (`Layer.*`, no code) stand outside.
- **Rule:** a package depends only on lower levels; on its own level, only on its own family, another family's `.Abstractions` or a named foundation; modules use each other only through their contracts (ADR-0001). Enforced by a repo test reading the `ProjectReference` graph (`scripts/lib/packages.mjs` is the one home of the level table) and the same test over `src/js` `package.json`.
- **Two violations today:** `EntityFrameworkCore.Auditing` → `Modules.Audit.Contracts` (upward) and `EntityFrameworkCore.Idempotency` → `AspNetCore.Idempotency` (sideways). Fix: the audit wire contract moves to `Auditing.Abstractions`; the idempotency store port moves to a new level-1 package `Idempotency.Abstractions`.
- **Value objects (#27):** `[ValueObject<string>] readonly partial record struct EmailAddress;` (no positional `Value`: the generator owns the private constructor, so neither `new` nor `with` bypasses validation) with an own `Validate` returning a specific error (an error-kind record, usually `InvalidError`); the generator adds `Create` → `Result<TSelf, TError>`, native `IParsable`/`ISpanParsable` (`TryParse` = the bool/out variant minimal APIs bind), `From` (trusted, no validation) and catalog entry. Validated at the edge: the JSON converter, generated as `[JsonConverter]` on the type (invalid → 400 Problem Details naming the field; contract members of a value-object type are required) and `TryParse` binding (400 naming the parameter, generic message). Declared in `Domain.Shared`, so contracts, API and messages use them.
- **One catalog for IDs and value objects:** umbrella word **strongly typed value**: `IStronglyTypedValue<TSelf, TValue>`, `<Module>StronglyTypedValues.Catalog`, a visitor with `VisitId` / `VisitValueObject`, `AddStronglyTypedValues`; package `Moderato.Ids` → `Moderato.StronglyTypedValues` (+ `.Generators`, `EntityFrameworkCore.StronglyTypedValues`).
- **`TenantId`** stays in the multitenancy family, in its lowest package `MultiTenancy.Abstractions` (level 1, depends only on level 0), generated with `[ValueObject<string>]`. That package is allowed in `Domain.Shared` and contracts, so a multi-tenant app's contracts carry `TenantId`; an app without multitenancy never references it.
- **Audiences of the `.Abstractions` packages:** `MultiTenancy` and `Jobs` serve one audience; `Messaging` (15 of 23 types) and `Auditing` (4 of 13) also hold adapter or runtime ports that no app production project uses. Recommended: those ports move into the family's runtime package (`Moderato.Messaging`, `Moderato.Auditing`), as `Jobs` already does with `IJobBackend` (ADR-0020); no new packages (owner question in the section).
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
|`MultiTenancy.Abstractions` · `MultiTenancy`|- · `.Abstractions`, `Context`|-|1|ok (`.Abstractions` gets `StronglyTypedValues`, `Results` for the generated `TenantId`)|
|`Auditing.Abstractions` · `Auditing`|- · `.Abstractions`, `Context`|-|1|ok|
|`Jobs.Abstractions` · `Jobs` · `Jobs.InMemory`|- · `.Abstractions`, `Context`, `MultiTenancy.Abstractions`, `Modularity`, `Ids`, `Results` · `Jobs`|-|1|ok|
|`Messaging.Abstractions` · `Messaging` · `Messaging.InProcess`|`Results`, `Domain`, `Contracts` · `.Abstractions`, `Context`, `Ids`, `Modularity` · `Messaging`|-|1|ok|
|`AspNetCore.Endpoints`|`Modularity`, `Ids`, `Contracts`|ASP.NET Core|2|ok|
|`AspNetCore.ProblemDetails` · `.Auditing` · `.MultiTenancy`|lower levels only (`Results`, `Localization`, `Auditing.Abstractions`, `Context`, `MultiTenancy`)|ASP.NET Core|2|ok|
|`AspNetCore.ETags` · `.OpenApi` · `.Idempotency` · `.Bff`|lower levels + `AspNetCore.Endpoints` (same family); `.Bff` also `AspNetCore.MultiTenancy`|ASP.NET Core (+ OpenApi, Scalar, JsonPatch, OIDC)|2|ok|
|`EntityFrameworkCore.Ids` · `.Concurrency` · `.MultiTenancy` · `.Outbox`|lower levels|EF Core|2|ok|
|`EntityFrameworkCore.Auditing`|`Auditing(.Abstractions)`, `Messaging`, `MultiTenancy.Abstractions`, **`Modules.Audit.Contracts`**|EF Core|2|**violation: upward** (uses `AuditRecordedIntegrationEvent`)|
|`EntityFrameworkCore.Idempotency`|**`AspNetCore.Idempotency`**, `Modularity`|EF Core SQL Server|2|**violation: sideways** (implements `IIdempotencyStore`)|
|`Http`|`Context`|Http.Resilience|2|ok|
|`ServiceDefaults`|`Context`, `Messaging`, `Jobs`|ASP.NET Core, OpenTelemetry|2|ok|
|`Jobs.Hangfire` · `Messaging.AzureServiceBus`|`Jobs` · `Messaging`|Hangfire · Service Bus|2|ok|
|`Testing` · `Testing.Architecture` · `Testing.Integration`|`Domain`, `Results`, `Contracts` · same · `Contracts`, `Messaging`, `Jobs.InMemory`|xUnit, Testcontainers, ASP.NET Core testing|2|ok|
|`Modules.Audit.Contracts` · `Modules.Audit`|`Contracts`, `Auditing.Abstractions` · `.Contracts`, `Modularity`, `Messaging`, `EntityFrameworkCore.Outbox`, `AspNetCore.Endpoints`, `MultiTenancy.Abstractions`|ASP.NET Core, EF Core|3|ok|
|`Layer.*`|across levels|-|bundle|exempt (no code)|
|`Sdk`, `Analyzers(.CodeFixes)`, `Templates`|-|Roslyn|build tooling|exempt|

## Decision

### Owner decisions (2026-12-16)
- No metaphor names (atoms, molecules, …): packages are grouped by plain, numbered **package levels** that show reusability and dependency direction.
- Package `Moderato.Ids` → `Moderato.StronglyTypedValues`.
- `TenantId` stays in the multitenancy family, in `MultiTenancy.Abstractions`, generated with `[ValueObject<string>]`; that package depends only on level 0 and is allowed in `Domain.Shared` and contracts, so apps without multitenancy never see it.
- Confirmed defaults (no objection): new `Moderato.Idempotency.Abstractions`; `Contracts` on level 0 and `Domain` on level 1; the trusted factory is named `From`; JSON through a generated `[JsonConverter]` attribute instead of registration.

### Package levels
|Level|Holds|May depend on|Who may use it|
|-|-|-|-|
|0|no dependencies beyond the BCL and in-box `Microsoft.Extensions.*.Abstractions`; types that travel (values, results, paging); reusable in every app|other level-0 packages (acyclic: `Results` ← `StronglyTypedValues`; `Contracts` stands alone)|every project: `Domain.Shared`, `Domain`, `Application.Contracts`, messages, API, clients|
|1|framework building blocks without third-party or host technology; ports (`.Abstractions`), their default implementation and in-memory/in-process adapters; opt-in per feature|level 0; on level 1: own family, another family's `.Abstractions`, or a foundation (`Domain`, `Context`, `Modularity`, `Localization`)|`Domain` (`Moderato.Domain` and contract-safe packages), `Application` (`.Abstractions`), hosts|
|2|integrations that bind a technology: ASP.NET Core, EF Core, a third-party library or service, a test framework|levels 0 and 1; on level 2: own family only (`AspNetCore.*` → `AspNetCore.Endpoints`)|`Api`, `Infrastructure.*`, hosts, tests|
|3|reusable business modules `Moderato.Modules.<Name>.*` (and, by the same rule, app modules)|levels 0–2; another module only through its contracts (ADR-0001, MOD0502)|hosts|

- Family = the name segment after `Moderato.` (`Jobs`, `Messaging`, `AspNetCore`, `EntityFrameworkCore`, `Testing`).
- **Contract-safe** level-1 package: an opt-in family's lowest package that depends only on level 0 and holds only types that travel or technology-free interfaces; it is marked in the level table and allowed in `Domain.Shared` and contracts. Today: `MultiTenancy.Abstractions` (`TenantId`, `ITenantContext`, `ITenantCatalog`). An app that does not use the family never references it.
- Outside the levels: build tooling (`Sdk`, `Analyzers`, `Templates`: no runtime references) and bundles (`Layer.*`: no code, bundle per module project layer). A Roslyn generator sits on the level of the types it generates against (`StronglyTypedValues.Generators`, `Localization.Generators` → level 0).
- Module project layers: `Domain.Shared` and `Application.Contracts` see level 0 and contract-safe packages; `Domain` adds `Moderato.Domain` (the one other level-1 package allowed there, as MOD0504 already says); `Application` adds `.Abstractions` packages. This keeps ADR-0012 (Domain.Shared does not see `Moderato.Domain`).
- Level by role, not only by references: `Domain` has none but is level 1 (an aggregate base never goes into contracts); `Contracts` is level 0 (paging types travel; it has no dependency and is used in every contract).
- `src/js`: same levels, same rule over `package.json` dependencies and peers. Level 0: `ui-contracts`. Level 1: `api`, `i18n`. Level 2: `ui-tailwind` (react-aria), `shell` (router, query, forms). Tooling: `tsconfig`, `eslint-config`, `size-budget`, `generators`. No violations today.

### Enforcement
- The level table has one home: `scripts/lib/packages.mjs` (replaces `CORE`/`APPLICATION`/`EDGES`; it also marks contract-safe packages; solution folders follow the levels: `/Build/`, `/Level0/`, `/Level1/`, `/Level2/`, `/Modules/`, `/Testing/` (level 2, kept as its own folder to find), `/Layers/`, `/Templates/`). `new-package.mjs` refuses a package without a level.
- A script test (`scripts/tests/package-levels.test.mjs`, run by CI with the other script tests) reads every `src/dotnet/*/*.csproj` and `src/js/packages/*/package.json` and fails on a dependency on a higher level, a same-level dependency that breaks the rule above, a contract-safe package that depends on more than level 0, or a package without a level; each message names both packages and the rule. Not in `Moderato.Testing.Architecture`: that package checks apps, this is a rule of the framework repository.
- Apps keep their module layering rules (`ModuleConventions`, MOD05xx), but the allowed-package lists come from the level table: `BclOnlyReferences` (`Moderato.Analyzers/Architecture/BclOnlyReferences.cs`, MOD0503/MOD0504) and `ModuleConventions.References` (`BclOnlyNames`) hard-code `Moderato.Results`, `Moderato.Ids`, `Moderato.Domain`, `Moderato.Contracts` and the two bundles. They cannot read the script at run time, so the level test asserts that both lists equal "level 0 + contract-safe packages + `Moderato.Domain` + `Layer.Domain`/`Layer.Contracts`"; a new level-0 or contract-safe package fails the test until both lists have it.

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
- **MultiTenancy**: one thing. Every consumer uses `TenantId` with `ITenantContext` or `ITenantCatalog`; `TenantInfo` only comes back from the catalog. Small (41 API lines), contract-safe already.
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
- Levels: unchanged, all level 1. `AspNetCore.Auditing` gains a reference to `Moderato.Auditing` (level 2 → 1, allowed). `MultiTenancy.Abstractions` stays the only contract-safe package; `Auditing.Abstractions` keeps the record model and wire contract, depends on nothing and is referenced by `Modules.Audit.Contracts` (level 3), not by app contracts.

|Family|Verdict|Recommendation|
|-|-|-|
|`MultiTenancy`|one audience|keep as is|
|`Jobs`|one audience|keep; `IRecurringJobs` → `Moderato.Jobs`, next to its adapter ports|
|`Auditing`|app API + record model + runtime ports|keep app API and record model (+ wire contract) in `.Abstractions`; `IAuditContext`, `IAuditPolicy`, `AuditFieldMode`, `IAuditRecordSink` → `Moderato.Auditing`|
|`Messaging`|app API + adapter ports|`.Abstractions` keeps the 8 app-facing types; the 15 transport/store ports and registry types → `Moderato.Messaging`, namespace `Moderato.Messaging` (amends ADR-0019 to the ADR-0020 rule)|

- Rule for every family (into the `packages` overview and the `new-package` guidance): `.Abstractions` = what app code and contracts reference (interfaces it calls or implements, primitive types); ports that only adapters implement live in the family's runtime package. An own port package only when an adapter must exist without the runtime.
- **Owner question:** move the adapter and runtime ports into the runtime packages as above (recommended), keep everything in `.Abstractions` like `Logging.Abstractions` (no break, larger app surface), or give the ports own packages (three more)?

### What moves
|Move|Why|Break|
|-|-|-|
|`AuditRecordedIntegrationEvent`, `AuditWireValue` → `Moderato.Auditing.Abstractions`|The framework produces the audit wire format in every module (ADR-0004); the audit module consumes it. `Modules.Audit.Contracts` keeps the query, list item and permissions|namespace change (`!`, upgrade guide)|
|`IIdempotencyStore`, `IdempotencyKey`, `IdempotencyRequest`, `IdempotentResponse`, `IdempotencyClaim` → new `Moderato.Idempotency.Abstractions` (level 1)|The store port is not HTTP; EF implements it without ASP.NET Core; jobs and message handlers can reuse it later|namespace change; new package (owner-confirmed, no third-party dependency)|
|`Moderato.Ids` → `Moderato.StronglyTypedValues` (+ `.Generators`, `EntityFrameworkCore.Ids` → `EntityFrameworkCore.StronglyTypedValues`)|IDs and value objects share the package (below)|package and namespace rename|
|`Localization` and `Modularity` rows in the overview|Overview groups = levels|docs only|
|`BclOnlyReferences` (MOD0503/MOD0504) and `ModuleConventions` allowed lists: `Moderato.Ids` → `Moderato.StronglyTypedValues`, add `Moderato.MultiTenancy.Abstractions`|Package rename; contract-safe packages; lists checked against the level table|a multi-tenant module's `Domain.Shared`/contracts may reference `MultiTenancy.Abstractions`|
|`MultiTenancy.Abstractions` references `StronglyTypedValues` and `Results` (+ the generator)|Generated `TenantId` (`Create` → `Result`); stays contract-safe (level 0 only)|`TenantId` constructor (below)|
|If the owner accepts the audience split (below): `IMessageTransport`, `SendFailure`, `IMessagePump`, `DeliveryResult`, `DeliveryStatus`, `MessageEnvelope`, `IOutboxStore`, `OutboxMessage`, `OutboxBacklog`, `IInboxStore`, `IOutboxSignal`, `IMessagingRegistry`, `MessagePublication`, `MessageSubscription`, `DomainEventHandlerRegistration` → `Moderato.Messaging` (namespace `Moderato.Messaging`)|Adapter ports and runtime model; no app production project uses them; every user already references `Moderato.Messaging`|namespace change for adapters, the template's Service Bus convention test and flow tests (`IMessagePump`)|
|Same condition: `IAuditContext`, `IAuditPolicy`, `AuditFieldMode`, `IAuditRecordSink` → `Moderato.Auditing`|Runtime ports between `Auditing`, `EntityFrameworkCore.Auditing`, `AspNetCore.Auditing`|namespace change; `AspNetCore.Auditing` references `Moderato.Auditing`|
|Same condition: `IRecurringJobs` → `Moderato.Jobs`|Called only by the runtime at host start, next to `IJobBackend`/`IRecurringJobBackend`|namespace change (no app user)|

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
- `TenantId` becomes `[ValueObject<string>] readonly partial record struct TenantId;` with `Validate` → `InvalidTenantIdError : InvalidError`, and stays in `Moderato.MultiTenancy.Abstractions` (contract-safe, above): tenancy is opt-in, so only multi-tenant apps reference it, and their `Domain`, `Domain.Shared`, contracts and messages may carry it. `new TenantId("x")` no longer exists: callers use `Create`, `TryParse` or `From` (breaking, upgrade guide). `AddMultiTenancy` registers the catalog that holds it.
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
|`TenantId` in a new `Moderato.MultiTenancy.Primitives` or in `Moderato.StronglyTypedValues`|One more package for one type; a tenancy concept in a generic package|
|Separate catalogs for IDs and value objects|Every layer registers and walks two; the owner asked to share|
|`CommonErrors` static shortcuts|See above|
|Adapter ports stay in `.Abstractions` (today's messaging; `Logging.Abstractions` style)|The native reason (providers without the default implementation) does not hold: every Moderato adapter references the runtime; costs app surface and tokens|
|Own port package per family (`Moderato.Messaging.Transport`, …)|Up to three packages with no consumer that needs them (ADR-0006)|

## Consequences
- A new package gets a level at creation; a wrong reference fails a fast script test with a message naming the rule.
- Breaking (pre-1.0, `!` + upgrade guide): `Moderato.Ids` rename, catalog and registration names (right after #25/#26, before a release ships them), `TenantId` constructor, audit wire contract and idempotency store namespaces, adapter/runtime ports out of `.Abstractions` (if accepted), ID JSON registration (`Converters.AddStronglyTypedIds`) replaced by the generated attribute.
- Generators now cover translations, strongly typed IDs and value objects: ADR-0012's list grows by one.
- MOD0503/MOD0504 and `ModuleConventions` admit `MultiTenancy.Abstractions` in `Domain.Shared`, `Domain` and contracts.
- To do after acceptance (issues): level table + test (`scripts/lib/packages.mjs`, `package-levels.test.mjs`), overview regrouping; `Idempotency.Abstractions`; audit wire contract move; package rename + catalog rework (#25 follow-up); #27 generator; generated `TenantId` + allowed lists; Banking `CustomerName` snippet; serializer options (`RespectRequiredConstructorParameters`) + required-member analyzer; skills (`packages`, `dotnet-backend` domain modelling and data access: no LINQ over `.Value`), glossary.
