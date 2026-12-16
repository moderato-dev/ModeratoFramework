# ADR-0042: Package tiers (atoms, molecules, integrations, modules), value objects as atoms, no error shortcuts

Proposed · framework · 2026-12-16

Amends ADR-0012 (package structure) and ADR-0023 (typed IDs) when accepted. Settles #27.

## In short
- **Four package tiers**, each package in exactly one: **atoms** (BCL only, usable in every project incl. `Domain.Shared`, contracts, messages: `Results`, strongly typed IDs + value objects + their generator, `Contracts` incl. `TenantId`), **molecules** (framework building blocks on atoms, no third-party or host technology: `Domain`, `Context`, `Modularity`, `Localization`, `MultiTenancy`, `Auditing`, `Jobs`, `Messaging` and their in-memory adapters), **integrations** (bind a technology: `AspNetCore.*`, `EntityFrameworkCore.*`, `Http`, `ServiceDefaults`, `Jobs.Hangfire`, `Messaging.AzureServiceBus`, `Testing.*`), **modules** (`Modules.*`). Build tooling (`Sdk`, `Analyzers`, `Templates`) and bundles (`Layer.*`, no code) stand outside.
- **Rule:** a package references only lower tiers; inside a tier, another family only through its `.Abstractions` (or a tier foundation without one); modules use each other only through their contracts (ADR-0001). Enforced by a repo test reading the `ProjectReference` graph (`scripts/lib/packages.mjs` is the one home of the tier table) and the same test over `src/js` `package.json`.
- **Two violations today:** `EntityFrameworkCore.Auditing` → `Modules.Audit.Contracts` (upward) and `EntityFrameworkCore.Idempotency` → `AspNetCore.Idempotency` (sideways). Fix: the audit wire contract moves to `Auditing.Abstractions`; the idempotency store port moves to a new molecule `Idempotency.Abstractions`.
- **Value objects (#27):** `[ValueObject<string>] readonly partial record struct EmailAddress;` (no positional `Value`: the generator owns the private constructor, so neither `new` nor `with` bypasses validation) with an own `Validate` returning a specific error (an error-kind record, usually `InvalidError`); the generator adds `Create` → `Result<TSelf, TError>`, native `IParsable`/`ISpanParsable` (`TryParse` = the bool/out variant minimal APIs bind), `From` (trusted, no validation) and catalog entry. Validated at the edge: the JSON converter, generated as `[JsonConverter]` on the type (invalid → 400 Problem Details naming the field; contract members of a value-object type are required) and `TryParse` binding (400 naming the parameter, generic message). Declared in `Domain.Shared`, so contracts, API and messages use them.
- **One catalog for IDs and value objects:** umbrella word **strongly typed value**: `IStronglyTypedValue<TSelf, TValue>`, `<Module>StronglyTypedValues.Catalog`, a visitor with `VisitId` / `VisitValueObject`, `AddStronglyTypedValues`; package `Moderato.Ids` → `Moderato.StronglyTypedValues` (+ `.Generators`, `EntityFrameworkCore.StronglyTypedValues`). `TenantId` becomes a generated value object and moves to an atom (recommended: `Moderato.Contracts`), so `Domain`, `Domain.Shared` and contracts can use it.
- **No `CommonErrors.NotFound(...)` shortcuts:** concrete module errors stay one-line specific records (`OrderNotFoundError(OrderId Id) : NotFoundError`) so union switches, translation keys and typed parameters keep working.

## Context
- Owner, 2026-12-16: "we have some atom libraries and then molecules... value objects are atoms. Multi tenancy is more like molecule or pattern." ADR-0012 says "only the dependencies of their layer", but the layers were never listed as a rule, and the overview groups (Core, Application, Edges) and the solution folders (`scripts/lib/packages.mjs`: `CORE`, `APPLICATION`, `EDGES`) disagree: `Localization` is Core in the script and Application in the overview; `Modularity` is Application in the script and Edges in the overview.
- "Layer" already means two things: a module's project layer (`Domain`, `Application`, `Api`) and the bundles `Moderato.Layer.*`. A third meaning would make names ambiguous, so this ADR uses **tier**.
- "Pattern" is overloaded too (result pattern, outbox pattern, both molecules); the top framework tier binds technologies, so it is called **integrations**.
- #27: validated values (`TenantId`, Banking's `CustomerName`) are hand-written: `Create`, parsing, JSON, EF, OpenAPI each time. #25 renamed IDs to `[StronglyTypedId]` / `AddStronglyTypedIds` / `<Module>StronglyTypedIds.Catalog`; #26 added `GuidKind` and generated `New`. #15 (in flight) makes error kinds abstract bases: `NotFoundError`, `InvalidReferenceError`, `StateConflictError`, `RuleViolationError`, `InvalidError`, `ConcurrencyError`; specific errors carry domain identity, never field names.
- Owner decisions for value objects (2026-12-16): `Create` returns `Result<TSelf, DomainError-kind>`, `Validate` returns an error-kind instance; also native `IParsable<TSelf>` with a bool/out variant; validated at the edge by the generated JSON converter (400 naming the field) and by `TryParse` binding; usable outside the domain (contracts, API, messages); IDs and value objects share one catalog/visitor/converters ("share, but maybe rework"; a broader name than `IIdCatalog`, native naming); `TenantId` gets generated.
- Forces: minimal dependencies (ADR-0006), generators only for translations and strongly typed IDs (ADR-0012, ADR-0008; value objects extend that list), no reflection (ADR-0023), modules may become services (ADR-0001).

### Current dependencies (csproj `ProjectReference`, 2026-12-16)
|Package|Moderato references|Third party / framework|Tier|Verdict|
|-|-|-|-|-|
|`Results`|-|-|atom|ok|
|`Ids` (→ `StronglyTypedValues`)|-|in-box DI abstractions|atom|ok (gets `Results` for `Create`)|
|`Ids.Generators`, `Localization.Generators`|- (Roslyn)|Roslyn|atom (companion)|ok|
|`Contracts`|-|-|atom|ok|
|`Domain`|-|-|molecule|ok (no deps, but an aggregate base is not for contracts: tier by role)|
|`Context`, `Modularity`|-|in-box abstractions|molecule (foundations)|ok|
|`Localization`|`Results`|`Microsoft.Extensions.Localization.Abstractions`|molecule|ok|
|`MultiTenancy.Abstractions` · `MultiTenancy`|- · `.Abstractions`, `Context`|-|molecule|ok (`TenantId` moves out to `Contracts`)|
|`Auditing.Abstractions` · `Auditing`|- · `.Abstractions`, `Context`|-|molecule|ok|
|`Jobs.Abstractions` · `Jobs` · `Jobs.InMemory`|- · `.Abstractions`, `Context`, `MultiTenancy.Abstractions`, `Modularity`, `Ids`, `Results` · `Jobs`|-|molecule|ok|
|`Messaging.Abstractions` · `Messaging` · `Messaging.InProcess`|`Results`, `Domain`, `Contracts` · `.Abstractions`, `Context`, `Ids`, `Modularity` · `Messaging`|-|molecule|ok|
|`AspNetCore.Endpoints`|`Modularity`, `Ids`, `Contracts`|ASP.NET Core|integration|ok|
|`AspNetCore.ProblemDetails` · `.Auditing` · `.MultiTenancy`|lower tiers only (`Results`, `Localization`, `Auditing.Abstractions`, `Context`, `MultiTenancy`)|ASP.NET Core|integration|ok|
|`AspNetCore.ETags` · `.OpenApi` · `.Idempotency` · `.Bff`|lower tiers + `AspNetCore.Endpoints` (same family); `.Bff` also `AspNetCore.MultiTenancy`|ASP.NET Core (+ OpenApi, Scalar, JsonPatch, OIDC)|integration|ok|
|`EntityFrameworkCore.Ids` · `.Concurrency` · `.MultiTenancy` · `.Outbox`|lower tiers|EF Core|integration|ok|
|`EntityFrameworkCore.Auditing`|`Auditing(.Abstractions)`, `Messaging`, `MultiTenancy.Abstractions`, **`Modules.Audit.Contracts`**|EF Core|integration|**violation: upward** (uses `AuditRecordedIntegrationEvent`)|
|`EntityFrameworkCore.Idempotency`|**`AspNetCore.Idempotency`**, `Modularity`|EF Core SQL Server|integration|**violation: sideways** (implements `IIdempotencyStore`)|
|`Http`|`Context`|Http.Resilience|integration|ok|
|`ServiceDefaults`|`Context`, `Messaging`, `Jobs`|ASP.NET Core, OpenTelemetry|integration|ok|
|`Jobs.Hangfire` · `Messaging.AzureServiceBus`|`Jobs` · `Messaging`|Hangfire · Service Bus|integration|ok|
|`Testing` · `Testing.Architecture` · `Testing.Integration`|`Domain`, `Results`, `Contracts` · same · `Contracts`, `Messaging`, `Jobs.InMemory`|xUnit, Testcontainers, ASP.NET Core testing|integration|ok|
|`Modules.Audit.Contracts` · `Modules.Audit`|`Contracts`, `Auditing.Abstractions` · `.Contracts`, `Modularity`, `Messaging`, `EntityFrameworkCore.Outbox`, `AspNetCore.Endpoints`, `MultiTenancy.Abstractions`|ASP.NET Core, EF Core|module|ok|
|`Layer.*`|across tiers|-|bundle|exempt (no code)|
|`Sdk`, `Analyzers(.CodeFixes)`, `Templates`|-|Roslyn|build tooling|exempt|

## Decision

### Tiers
|Tier|Admits|May reference|Who may use it|
|-|-|-|-|
|1 Atoms|BCL and in-box `Microsoft.Extensions.*.Abstractions` only; types that travel (values, results, paging)|other atoms (acyclic: `Results` ← `StronglyTypedValues`; `Contracts` stands alone)|every project: `Domain.Shared`, `Domain`, `Application.Contracts`, messages, API, clients|
|2 Molecules|framework building blocks without third-party or host technology; ports (`.Abstractions`), their default implementation and in-memory/in-process adapters|atoms; inside the tier: own family, another family's `.Abstractions`, or a foundation (`Domain`, `Context`, `Modularity`, `Localization`)|`Domain` (only `Moderato.Domain`; `Domain.Shared` none), `Application` (`.Abstractions`), hosts|
|3 Integrations|binds a technology: ASP.NET Core, EF Core, a third-party library or service, a test framework|atoms, molecules; inside the tier: own family only (`AspNetCore.*` → `AspNetCore.Endpoints`)|`Api`, `Infrastructure.*`, hosts, tests|
|4 Modules|reusable business modules `Moderato.Modules.<Name>.*` (and, by the same rule, app modules)|tiers 1–3; another module only through its contracts (ADR-0001, MOD0502)|hosts|

- Family = the name segment after `Moderato.` (`Jobs`, `Messaging`, `AspNetCore`, `EntityFrameworkCore`, `Testing`).
- Outside the tiers: build tooling (`Sdk`, `Analyzers`, `Templates`: no runtime references) and bundles (`Layer.*`: no code, bundle per module project layer). A Roslyn generator belongs to the tier of the types it generates against (`StronglyTypedValues.Generators`, `Localization.Generators` → atoms).
- Module project layers: `Domain.Shared` and `Application.Contracts` see atoms only; `Domain` sees atoms + `Moderato.Domain` (the one molecule allowed there, as MOD0504 already says); `Application` adds `.Abstractions` molecules. This keeps ADR-0012 (Domain.Shared does not see `Moderato.Domain`).
- Tier by role, not only by references: `Domain` has none but is a molecule (an aggregate base never goes into contracts); `Contracts` is an atom (paging types travel). Deviation from the first sketch, which listed `Contracts` as a molecule: it has no dependency and is used in every contract.
- `src/js`: same tiers, same rule over `package.json` dependencies and peers. Atoms: `ui-contracts`. Molecules: `api`, `i18n`. Integrations: `ui-tailwind` (react-aria), `shell` (router, query, forms). Tooling: `tsconfig`, `eslint-config`, `size-budget`, `generators`. No violations today.

### Enforcement
- The tier table has one home: `scripts/lib/packages.mjs` (replaces `CORE`/`APPLICATION`/`EDGES`; the solution folders become `/Build/`, `/Atoms/`, `/Molecules/`, `/Integrations/`, `/Modules/`, `/Testing/` (integrations, kept as its own folder to find), `/Layers/`, `/Templates/`). `new-package.mjs` refuses a package without a tier.
- A script test (`scripts/tests/tiers.test.mjs`, run by CI with the other script tests) reads every `src/dotnet/*/*.csproj` and `src/js/packages/*/package.json` and fails on a reference to a higher tier, a sideways reference that breaks the in-tier rule, or a package without a tier; each message names both packages and the rule. Not in `Moderato.Testing.Architecture`: that package checks apps, this is a rule of the framework repository.
- Apps keep their module layering rules (`ModuleConventions`, MOD05xx), but the allowed-package lists come from the tier table: `BclOnlyReferences` (`Moderato.Analyzers/Architecture/BclOnlyReferences.cs`, MOD0503/MOD0504) and `ModuleConventions.References` (`BclOnlyNames`) hard-code `Moderato.Results`, `Moderato.Ids`, `Moderato.Domain`, `Moderato.Contracts` and the two bundles. They cannot read the script at run time, so the tier test asserts that both lists equal "atoms + `Moderato.Domain` + `Layer.Domain`/`Layer.Contracts`"; a new atom fails the test until both lists have it.

### What moves
|Move|Why|Break|
|-|-|-|
|`AuditRecordedIntegrationEvent`, `AuditWireValue` → `Moderato.Auditing.Abstractions`|The framework produces the audit wire format in every module (ADR-0004); the audit module consumes it. `Modules.Audit.Contracts` keeps the query, list item and permissions|namespace change (`!`, upgrade guide)|
|`IIdempotencyStore`, `IdempotencyKey`, `IdempotencyRequest`, `IdempotentResponse`, `IdempotencyClaim` → new `Moderato.Idempotency.Abstractions` (molecule)|The store port is not HTTP; EF implements it without ASP.NET Core; jobs and message handlers can reuse it later|namespace change; new package (owner approval, no third-party dependency)|
|`Moderato.Ids` → `Moderato.StronglyTypedValues` (+ `.Generators`, `EntityFrameworkCore.Ids` → `EntityFrameworkCore.StronglyTypedValues`)|IDs and value objects share the package (below)|package and namespace rename|
|`Localization` and `Modularity` rows in the overview|Overview groups = tiers|docs only|
|`BclOnlyReferences` (MOD0503/MOD0504) and `ModuleConventions` allowed lists: `Moderato.Ids` → `Moderato.StronglyTypedValues`|Package rename; lists checked against the tier table|analyzer behaviour unchanged|
|`TenantId` → `Moderato.Contracts`|Used by `Domain`, `Domain.Shared`, contracts and messages; `MultiTenancy.Abstractions` keeps `ITenantContext`, `ITenantCatalog`|namespace change|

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
- `TenantId` becomes `[ValueObject<string>] readonly partial record struct TenantId;` with `Validate` → `InvalidTenantIdError : InvalidError`, and moves to an atom: `Domain`, `Domain.Shared`, contracts and messages carry it, and the owner calls value objects atoms. Options: (a) `Moderato.Contracts` (recommended: already an atom allowed everywhere, holds wire types; no new package); (b) a new atom `Moderato.MultiTenancy.Primitives` (clear family, one more package); (c) `Moderato.StronglyTypedValues` (rejected: a tenancy concept in a generic package). `MultiTenancy.Abstractions` keeps `ITenantContext`/`ITenantCatalog`. `new TenantId("x")` no longer exists: callers use `Create`, `TryParse` or `From` (breaking, upgrade guide). `AddMultiTenancy` registers the catalog that holds it.
- Banking's `CustomerName` (snippet `customer-name`) moves to the generator; `FromStorage` on value objects becomes `From` (aggregates keep `FromStorage`).

### One catalog for IDs and value objects
- Umbrella term **strongly typed value**: a `readonly partial record struct` wrapping one primitive, generated from `[StronglyTypedId]` or `[ValueObject]`.
- `IStronglyTypedValue<TSelf, TValue> : IEquatable<TSelf>, ISpanParsable<TSelf>` with `TValue Value` and `static abstract TSelf From(TValue)`. `IId<TSelf, TValue>` and `IValueObject<TSelf, TValue>` derive from it; `IValueObject` adds `static abstract bool TryCreate(TValue value, out TSelf result, out DomainError? error)` so generic converters validate without knowing `TError` (the public `Create` keeps the specific type).
- Catalog `IStronglyTypedValueCatalog`, generated as `<Module>StronglyTypedValues.Catalog` (one per assembly, ordered by full type name); visitor `IStronglyTypedValueVisitor` with `VisitId<TId, TValue>()` and `VisitValueObject<TValueObject, TValue>()`: each layer treats them apart where it matters (EF value generation and `New` only for IDs; JSON validation only for value objects) and shares the rest through generic helpers. Registration `services.AddStronglyTypedValues(BankingStronglyTypedValues.Catalog)`; JSON `options.Converters.AddStronglyTypedValues(...)`.
- Attributes stay specific (`[StronglyTypedId]`, `[ValueObject]`): the kind is visible at the declaration; the shared word appears only where both meet (interface, catalog, registration). This keeps #25's "same words for method, catalog and attribute" per kind and replaces its catalog name before a release ships it.
- Where things live: attributes, interfaces, catalog/visitor, `GuidKind`, `SqlServerSequentialGuid` and the System.Text.Json converter base class in `Moderato.StronglyTypedValues` (atom; depends on `Results`); the generator in `Moderato.StronglyTypedValues.Generators` (atom companion, in `Layer.Domain` and added to `Layer.Contracts`); EF converters in `Moderato.EntityFrameworkCore.StronglyTypedValues`; OpenAPI in `Moderato.AspNetCore.OpenApi`.
- JSON: the generator puts `[JsonConverter(typeof(EmailAddressJsonConverter))]` on each type (a generated closed subclass of `StronglyTypedValueJsonConverter<TSelf, TValue>`, also for IDs). Recommended over registration from the catalog: System.Text.Json honours the attribute with reflection and in source-generated contexts (AOT-safe, parameterless converter), and every serializer gets it without wiring: ASP.NET Core, `JobSerializer` and `MessageSerializer` (which today each call `Converters.AddStronglyTypedIds(catalog)`), test clients and other consumers of a contracts assembly. Dictionary keys use the converter's `ReadAsPropertyName`/`WriteAsPropertyName`. The catalog stays for EF Core converters and OpenAPI schemas; the JSON registration goes away.

### Package name options
|Option|For|Against|
|-|-|-|
|**`Moderato.StronglyTypedValues`** (recommended)|Same word as interface, catalog and registration; unambiguous|Long|
|`Moderato.ValueObjects` (IDs are value objects in DDD; Vogen's model)|DDD term, short|"Value object" in the glossary and skills means validated and includes multi-field records that are not in the catalog; IDs never validate (#25)|
|`Moderato.Values` / `Moderato.Primitives`|Short|Ambiguous ("values" of what; "primitives" are what they wrap)|
|Keep `Moderato.Ids`|No rename|Wrong name once value objects live there|

### Static error shortcuts (`CommonErrors.NotFound(...)`)
- Evaluated: a shortcut must return a concrete type. A shared `NotFound(string entity, object id)` record would (1) collapse `OrderNotFoundError | OrderNotPendingError` unions into one framework type, so exhaustive switches (ADR-0002, MOD analyzers) lose their cases; (2) share one translation key and lose typed placeholders (`Localization.Generators` reads the record's properties); (3) carry `object` instead of `OrderId`. Generic `NotFoundError<TId>` keeps typing but still shares one code across modules and hides which use case can fail how.
- Decision: no shortcuts. Explicitness comes from the specific record, one line in `Domain.Shared`: `public sealed record OrderNotFoundError(OrderId Id) : NotFoundError("orders.not-found");`. The feature template and `new-feature` keep generating it. Framework-owned concrete errors stay where the failure is truly generic (`ConcurrencyConflictError`, `StaleVersionError`).

## Rejected
|Alternative|Why|
|-|-|
|Keep ADR-0012's implicit "dependencies of their layer"|Not testable; groups already disagree between overview and script|
|Name the tiers "layers"|Clashes with module project layers and `Moderato.Layer.*`|
|"Patterns" for tier 3|Result and outbox patterns are molecules; the tier's trait is binding a technology|
|Tier only by references (`Domain` = atom)|Would admit aggregates into contracts|
|Architecture test in `Moderato.Testing.Architecture` or NetArchTest/ArchUnitNET|Apps don't need the framework's own graph; csproj/package.json are enough; ADR-0012 defers external libraries|
|`Modules.*.Contracts` as molecules (to allow `EntityFrameworkCore.Auditing`)|Splits a module across tiers; the audit wire format is the framework's own|
|Keep `IIdempotencyStore` in `AspNetCore.Idempotency` and allow the sideways reference|EF integration would load ASP.NET Core; exception list grows|
|Vogen for value objects|`From` throws, no `Result`, own exception and validation types; would not share our catalog/visitor (same reasons as ADR-0023)|
|Value objects with a public validating constructor (today's `TenantId`)|Exceptions for expected failures (ADR-0002); no `Result` to switch on|
|Positional value objects (`record struct X(string Value)`) like IDs|Public constructor and `with { Value = … }` bypass `Validate`|
|JSON converters registered from the catalog (today's IDs)|Three registration points (ASP.NET Core, jobs, messages) plus every client; the attribute needs none and is AOT-safe|
|Keep `TenantId` in `MultiTenancy.Abstractions` (molecule)|`Domain.Shared` and contracts may not see molecules; contradicts "value objects are atoms"|
|Separate catalogs for IDs and value objects|Every layer registers and walks two; the owner asked to share|
|`CommonErrors` static shortcuts|See above|

## Consequences
- A new package gets a tier at creation; a wrong reference fails a fast script test with a message naming the rule.
- Breaking (pre-1.0, `!` + upgrade guide): `Moderato.Ids` rename, catalog and registration names (right after #25/#26, before a release ships them), `TenantId` constructor and namespace, audit wire contract and idempotency store namespaces, ID JSON registration (`Converters.AddStronglyTypedIds`) replaced by the generated attribute.
- Generators now cover translations, strongly typed IDs and value objects: ADR-0012's list grows by one.
- To do after acceptance (issues): tier table + test (`scripts/lib/packages.mjs`, `tiers.test.mjs`), overview regrouping; `Idempotency.Abstractions`; audit wire contract move; package rename + catalog rework (#25 follow-up); #27 generator; `TenantId`; Banking `CustomerName` snippet; serializer options (`RespectRequiredConstructorParameters`) + required-member analyzer; skills (`packages`, `dotnet-backend` domain modelling and data access: no LINQ over `.Value`), glossary.
