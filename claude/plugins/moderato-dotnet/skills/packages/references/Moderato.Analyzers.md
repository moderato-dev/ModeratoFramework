# Moderato.Analyzers

Roslyn analyzers that turn Moderato conventions into build errors: results never ignored, exhaustive error switches, `Is`/`Has`/`Can`/`Was`/`Had`, `TimeProvider` (no real clock in tests), no `IQueryable` from repositories, layer and module references, inline endpoint handlers with explicit binding sources, audited writes and idempotent creates, repeatable effects in message handlers and jobs, null guards only at the edge, optional filters with `WhereIf`, mappings in one place, short comments, code layout (primary constructors, guard clauses, `Match`). Code fixes ship in the same package (assembly `Moderato.Analyzers.CodeFixes`).

## Install
1. Nothing: `Moderato.Sdk` adds it to every project. Opt out per project with `<ModeratoAnalyzers>false</ModeratoAnalyzers>` (reason in the project file, human approval).
2. Severity Warning (MOD0109: Error); Moderato builds treat warnings as errors.

## Rules
|Id|Reports|Why|Fix|
|-|-|-|-|
|<a id="MOD0101"></a>MOD0101|A `[MustUse]` value (`Result<…>`, `Result.Ok()`, `Result.Fail(e)`), also of a (un)awaited `Task`/`ValueTask`, discarded: statement, `_ =`, local never read|An error must never be ignored silently|Check, `Match` or return it; tests assert on it|
|<a id="MOD0102"></a>MOD0102|`result.Value` without a dominating success check in the method|`Value` throws on a failure|Guard clause `if (r.IsFailure) return …;`|
|<a id="MOD0103"></a>MOD0103|Switch expression over an error union with `_`, `var`, `DomainError` (or an error kind), `{ }` or `not` arm; not when the arm only calls `Problems.From(error)` / `problems.From(error)` / `MessageOutcome.From(error)` on the switched error or the arm's designation (maps every error by its kind)|Defeats CS8509: a new error goes unmapped|One arm per case, or override a few and `_ => Problems.From(error)`|
|<a id="MOD0104"></a>MOD0104|Switch statement over an error union|Not checked for exhaustiveness|Switch expression|
|<a id="MOD0105"></a>MOD0105|`TError` of a result is not a `DomainError`-derived type or a union of them (`DomainError` itself included)|Callers must know what to handle|Specific error or union|
|<a id="MOD0106"></a>MOD0106|Type deriving from `DomainError` is not a sealed record|Value equality; no hierarchy a switch can catch at once|`sealed record`|
|<a id="MOD0107"></a>MOD0107|Domain error derives from no error kind (`NotFoundError`, `InvalidReferenceError`, `StateConflictError`, `RuleViolationError`, `InvalidError`, `ConcurrencyError`)|A boundary maps the kind (ADR-0018)|`sealed record X(…) : RuleViolationError("area.code")`|
|<a id="MOD0108"></a>MOD0108|`Match` on a `Result` without `success:` / `failure:` named, each on its own line, `)` on its own line|Two lambdas on one line hide which runs on success|Code fix|
|<a id="MOD0109"></a>MOD0109|An error, or `.Failure` of another result, that becomes a `Result` whose error type does not list it; also an error typed as `DomainError` and a `Failure` from a local|It compiles, and throws when it runs|Add the error to the union, or return another one|
|<a id="MOD0110"></a>MOD0110|A cast to the union (`(OpenAccountError)new …`) or `other.Error` returned as a result|The short form does the same and also widens|Code fix: the error itself, or `other.Failure`|
|<a id="MOD0201"></a>MOD0201|`bool`/`bool?` property, field or parameter not starting with `Is`/`Has`/`Can`/`Was`/`Had` (`IsBlocked`, `isBlocked`, `_isBlocked`, `WasOnSale`)|Booleans read as a question|Rename|
|<a id="MOD0301"></a>MOD0301|`DateTime.Now`/`UtcNow`/`Today`, `DateTimeOffset.Now`/`UtcNow`|Tests control time (`FakeTimeProvider`)|Code fix when a `TimeProvider` is in scope|
|<a id="MOD0302"></a>MOD0302|`TimeProvider.System` in a test project (production code not checked: the host registers it)|A real clock next to a fixture's fixed fake clock breaks once the calendar passes the fake date|The fixture's `FakeTimeProvider`; real time on purpose → suppress with a justification|
|<a id="MOD0401"></a>MOD0401|`IQueryable` (or `DbSet<T>`, also inside `Task<…>`/`Func<…>`) in a non-private member signature of a `*Repository` type, a `<M>.Domain` interface, or a public `<M>.Application.Contracts` type|Queries stay in the database project (ADR-0003)|Return materialized results; filters as data|
|<a id="MOD0402"></a>MOD0402|`Queryable.Skip` in a member returning `PagedResult<T>` (also `Task<…>`)|One count, one ordered page, projected in SQL|`ToPagedResultAsync(request, projection, ct)` ([Moderato.EntityFrameworkCore.Querying](Moderato.EntityFrameworkCore.Querying.md))|
|<a id="MOD0403"></a>MOD0403|`JsonSerializer` call in a module `Infrastructure.<Adapter>` project that uses EF Core (`DbContext` resolves)|EF Core maps the aggregate and its children (ADR-0050): a hand-serialized JSON column has no constraints and skips audit, tenant and schema checks|`OwnsMany` child table; a never-queried value list: `OwnsMany(...).ToJson()` or a primitive collection|
|<a id="MOD0404"></a>MOD0404|An optional filter on an `IQueryable` without `WhereIf`: `if (…) q = q.Where(…);` (no `else`), `… ? q.Where(…) : q`, or a condition on the request inside the predicate (`x == null \|\| r.X == x`); only where `Moderato.EntityFrameworkCore.Querying` is referenced, not in a subquery|One chain shows every filter of a list; the condition stays out of the SQL|`.WhereIf(query.X is not null, r => r.X == query.X)`|
|<a id="MOD0405"></a>MOD0405|In a use-case handler (`*Handler`, `IIntegrationEventHandler<T>`) a save that can follow another save, also in a loop: `SaveChanges`, `SaveAggregateAsync`, `SaveVersionedAsync`, or `Save…Async`/`Add…Async`/`Update…Async`/`Delete…Async`/`Remove…Async` of a `*Repository`; one save per branch is fine; jobs and test projects are not checked, nor saves hidden in a private method (convention test `HandlersWriteThroughOneRepository`)|One use case = one `SaveChanges` ([ADR-0021](../../../../../../docs/adr/0021-backend-reliability.md)): a crash in between leaves half the work|Second aggregate: from an integration event. Created with the change: `Add` on its own repository (`AddAggregate`), then the one save ([reliability.md](../../dotnet-backend/references/reliability.md))|
|<a id="MOD0501"></a>MOD0501|Module project references an outer layer of its own module|Dependencies point inwards|Move the code|
|<a id="MOD0502"></a>MOD0502|Module project references another module's project other than `Application.Contracts` (its `Domain.Shared` only via those contracts), a framework module other than its `.Contracts`, or `Moderato.Modules.Audit*` at all|Modules talk through contracts; the audit module can move to another process (ADR-0004)|Reference the contracts; audit through `Moderato.Auditing`|
|<a id="MOD0503"></a>MOD0503|`Domain`/`Domain.Shared` references a non-BCL-only assembly|Domain never loads EF Core, ASP.NET Core, infrastructure (ADR-0012)|Move the code, or allow an approved package|
|<a id="MOD0504"></a>MOD0504|`Domain.Shared` sees `Moderato.Domain`|ADR-0012|`Moderato.Results` + `Moderato.StronglyTypedValues` instead of `Moderato.Layer.Domain`|
|<a id="MOD0505"></a>MOD0505|`ArgumentNullException.ThrowIfNull(…)` or `new ArgumentNullException(…)` in `Domain`, `Domain.Shared`, `Application` or `Application.Contracts`; exempt: the methods of `IIntegrationEventHandler<T>` and `IJob<T>` (message and job input)|Inside the module nullable reference types are trusted; guards belong at the edge|Remove it, or declare the value nullable|
|<a id="MOD0506"></a>MOD0506|A type of the module's own `Application.Contracts` (integration events and their parts excluded) mapped outside a static `*Mappings` class in `Application`: an extension method returning it or a creation with more than two values (`Application`, `Api`); a read store projection that only copies members of an aggregate (`Infrastructure.*`)|One place per aggregate to find and change a mapping|`<Aggregate>Mappings.ToResponse()` / `ToListItem`; an ID response (≤ 1 more value) in the handler and a computed row in the read store are allowed|
|<a id="MOD0601"></a>MOD0601|The constant `static MessageType` of an integration event (`IIntegrationEvent<TSelf>`; also explicit implementations and constant interpolated strings) is not `<module>.<kebab-name>.v<n>`; a `MessageType` inherited from a base type is not checked at build time (registration checks it)|The wire name is stored with every message and must stay stable (ADR-0019); the module prefix is checked by `Publishes<T>()` on start|Fix the name before the first publish; a published name never changes: a new type with the next version|
|<a id="MOD0602"></a>MOD0602|In an `IIntegrationEventHandler<T>` or `IJob<T>`: `ScheduleAsync`/`EnqueueAsync` without `JobOptions.Deduplicate(...)` or a `DeduplicationKey`; `WithIdempotencyKey()` without a key; a key that is new on every run (`Guid.NewGuid()`, `<Id>.New()`, directly or through a local) in `Deduplicate`, `DeduplicationKey`, `WithIdempotencyKey` or a parameter named `idempotencyKey`. Not seen: a key an adapter makes itself, options from a parameter or method|Messages and jobs run at least once ([ADR-0021](../../../../../../docs/adr/0021-backend-reliability.md)); the inbox covers only the handler's own save|A key that is the same on every run: `MessageContext.MessageId`, an ID of the message or the aggregate|
|<a id="MOD0701"></a>MOD0701|A contract (type in `<M>.Application.Contracts`, or an integration event) has a non-nullable value-object property that is neither a constructor parameter nor `required`|System.Text.Json never calls the converter for an absent member: the value would stay an unvalidated `default` (ADR-0042)|Positional record parameter or `required`; optional: `EmailAddress?`|
|<a id="MOD0801"></a>MOD0801|A `Map*` call (a `Delegate` handler) inside an `IEndpoint` with a method group or delegate variable as handler|The endpoint reads as one expression: route, binding, answer|Inline lambda: `(...) => handler.HandleAsync(...).ToOk()`|
|<a id="MOD0802"></a>MOD0802|A parameter of that lambda without `[FromRoute]`/`[FromQuery]`/`[FromBody]`/`[FromHeader]`/`[FromForm]`/`[FromServices]`/`[FromKeyedServices]`/`[AsParameters]`; exempt: `CancellationToken`, `HttpContext`, `HttpRequest`, `HttpResponse`, `ClaimsPrincipal`, form files, `Stream`, `PipeReader`, a type with a static `BindAsync` (`IfMatchVersion`)|Inferred binding hides the source and changes when a type gains `TryParse` or a registration|Add the attribute|
|<a id="MOD0803"></a>MOD0803|An `ICommandHandler<,>` saves (as MOD0405) or calls `ISettingsWriter.ChangeAsync` without an `IAuditScopeFactory.Begin(...)` before it in the method; a method without one counts the other methods of the class; only where `Moderato.Auditing.Abstractions` is referenced|A change without a scope shows as `audit.unscoped` ([ADR-0004](../../../../../../docs/adr/0004-backend-audit-via-module-outbox.md))|`using var audit = audits.Begin("audit.<area>.<action>", ...);` before the save; the caller begins the scope: suppress with the reason|
|<a id="MOD0804"></a>MOD0804|`MapPost` in an `IEndpoint` that answers 201 (`ToCreated`, `Created`, `CreatedAtRoute`, `Status201Created`) without `.RequireIdempotencyKey()`; only where `Moderato.Idempotency.AspNetCore` is referenced|A client retry creates a second one ([ADR-0025](../../../../../../docs/adr/0025-backend-idempotency-transaction-design.md))|`.RequireIdempotencyKey()`; unique by another value: suppress with the reason|
|<a id="MOD0901"></a>MOD0901|Primary constructor of a class, a struct or a record with more than 3 parameters, without each parameter on its own line, `)` on its own line, `) : First,` and each further base type on its own line|One dependency per line: fast to read, one line per diff|Code fix|
|<a id="MOD0902"></a>MOD0902|A statement right after a guard clause (`if` without `else` whose statement is `return`/`throw`/`break`/`continue`/`yield break`) without a blank line|Blank lines group a method: load · act · save|Code fix|
|<a id="MOD0903"></a>MOD0903|A line longer than `max_line_length` (`.editorconfig`; default 120, `off` turns it off); the content lines of a multi-line string are not checked|The whole line visible in a review or a side-by-side diff|No fix: wrap arguments/parameters one per line, a comment at a word|
|<a id="MOD0904"></a>MOD0904|A `//` or `/* */` comment of more than two lines (region markers `// <snippet:…>` and the wire-up note of a generated feature not counted)|Comments: none by default, short when needed; every line costs each reader|Shorten or delete it; the why of a decision goes in an ADR|
|<a id="MOD0905"></a>MOD0905|An XML doc outside `<M>.Application.Contracts` and the enums of `<M>.Domain.Shared`, tests and hosts included|XML docs become the OpenAPI document; elsewhere they repeat the name|Delete it|

Suppressions (C# 15 `union` is a compiler-generated struct): MODS0001 suppresses CA1815 on a union; MODS0002 suppresses CA2225 on a conversion operator in a union (the widening operator, ADR-0018). No other rule fires on a union under `AnalysisLevel latest-all`. MODS0003 suppresses CA1034 (nested visible type) on a `DomainError` nested in a static `*Errors` class (`AccountErrors.NotFound`); other nested types keep it.

Code fix MOD0301: `DateTimeOffset.UtcNow` → `time.GetUtcNow()`, `DateTimeOffset.Now` → `time.GetLocalNow()`, `DateTime.UtcNow` → `time.GetUtcNow().UtcDateTime`, using a `TimeProvider` local, parameter, primary constructor parameter, field or property in scope. `DateTime.Now`/`Today`: no fix (`Kind` would change). Batch: `dotnet format analyzers --diagnostics MOD0301`. Layout fixes (MOD0108, MOD0901, MOD0902) in batch: `dotnet format analyzers --diagnostics MOD0108 MOD0901 MOD0902`.

## Recognition
- Results types by metadata name only (`Moderato.Results.Result`1`, `Result`2`, `DomainError`, the error kinds, `MustUseAttribute`; `IProblemFactory`, `Problems`, `MessageOutcome` for the MOD0103 exemption); `IEndpoint`, the ASP.NET Core binding attributes for MOD0801/MOD0802, by method name for MOD0804; error union = `union` whose cases all derive from `DomainError` (or are such unions).
- Test project = assembly name ends with `Tests` or references xUnit/NUnit/MSTest/TUnit. Exempt from MOD0102, MOD0105, MOD0107, MOD0602 and MOD0801 to MOD0804. `Moderato.Results` itself: exempt from MOD0101, MOD0102, MOD0105, MOD0106, MOD0107.
- Module project = assembly name `<M>.Domain.Shared`, `<M>.Domain`, `<M>.Application.Contracts`, `<M>.Application`, `<M>.Infrastructure.<Adapter>` (one segment), `<M>.Api`, `<M>.Module`; `<M>` is everything before the suffix (`Banking`, `Moderato.Modules.Audit`). `Moderato.*` framework packages, vendor assemblies (`Microsoft.*`, `System.*`, `Azure.*`, `OpenTelemetry.*`, e.g. `Microsoft.Extensions.AmbientMetadata.Application`), tests, hosts: not module projects (so a module cannot start with those prefixes), so name a host `<App>.Host`, never `*.Api`/`*.Module`.
- MOD0904 and MOD0905 cover every project of an app; projects named `Moderato.*` are exempt (packages document their public API).
- Layer rules run on all references the compiler sees, transitive ones included; they are reported at build (compilation end), not while typing.

Allowed references inside one module:

|From|May reference|
|-|-|
|`Domain.Shared`|—|
|`Domain`, `Application.Contracts`|`Domain.Shared`|
|`Application`|`Domain.Shared`, `Domain`, `Application.Contracts`|
|`Api`|`Application` and what it references|
|`Infrastructure.*`|`Application` and what it references, other `Infrastructure.*`|
|`Module`|everything|

BCL-only for MOD0503: the `Microsoft.NETCore.App` reference pack (on net11.0 this includes the pruned `Microsoft.Extensions.*.Abstractions`, `Options`, `Primitives`), `System.*`, `Microsoft.Bcl.*`, and `Moderato.Results`, `.StronglyTypedValues`, `.Domain`, `.Contracts`, `.Layer.Domain`, `.Layer.Contracts`.

## MOD0102 flow check
Recognised as a check of the same `r` (local, parameter, or field/property chain), anywhere in the enclosing blocks before the read:

```csharp
if (r.IsFailure)
    return r.Failure;          // also throw, break, continue, goto, yield break; block ending in one
if (!r.IsSuccess || other) { …; return; } // || on a guard, && inside a branch
if (r.IsSuccess) { use(r.Value); }        // also else of if (r.IsFailure), while (r.IsSuccess)
var v = r.IsFailure ? 0 : r.Value;        // ternary, &&, ||, == true/false, is true, is { IsSuccess: true }
r.Match(                                  // success lambda (prefer its parameter)
    success: _ => r.Value,
    failure: e => …
);
```

Limits: a check stored in a `bool` local, an `Assert`/`Debug.Assert`, a `switch` on `IsSuccess`, top-level statements and property patterns reading `Value` are not understood (reported, or for patterns not analysed); reassigning `r` between check and read is not detected (not reported). `r?.Value` is not analysed.

## Configure
|Setting (`.globalconfig`)|Default|Meaning|
|-|-|-|
|`dotnet_diagnostic.MOD0201.severity = none`|`warning`|Turn a rule off (any id); needs a reason and human approval, like the opt-out|
|`moderato.domain_allowed_references = NodaTime, Acme.*`|empty|Extra assemblies `Domain`/`Domain.Shared` may see; only packages approved as BCL-only (ADR-0006)|

## Left to review
- Whether a short comment is needed (constraint, invariant, workaround, surprise) and free of history: a judgement about meaning, a rule would guess.
- An inline projection of a computed row used by a second endpoint (→ a named read-layer type, mapped in `<Aggregate>Mappings`): the read store and its callers are in different projects, an analyzer sees one at a time; compiled code no longer shows that a projection was inline.
- One `<Aggregate>Mappings` per aggregate, not several: which aggregate a class belongs to is only its name. The folder is checked by `FoldersFollowTheAggregate()`.
- A null-or-empty guard on a string (`ArgumentException.ThrowIfNullOrEmpty`): it may protect an invariant.

## Left to `Moderato.Testing.Architecture`
- Handlers take a `CancellationToken` (reflection; CA2016 forwards it).
- Other convention tests in [convention-tests.md](../../dotnet-testing/references/convention-tests.md) (paged list endpoints, examples, AsyncAPI, error docs, audit config).

## Rules
- [Results and errors](../../dotnet-backend/references/results-and-errors.md) · [Architecture](../../dotnet-backend/references/architecture.md) · [Data access](../../dotnet-backend/references/data-access.md) · [Platform](../../dotnet-backend/references/platform.md)
- [Convention tests](../../dotnet-testing/references/convention-tests.md)
- ADR-0002, ADR-0003, ADR-0012, ADR-0015 (code fixes for upgrades), ADR-0018
