# ADR-0018: Result API

Accepted · backend · 2026-12-10 · amends ADR-0002

Amendment decided 2026-12-16: error kinds + `problems.From`, guard-clause return on its own line (#15, #16)

Amendment decided 2026-12-20: endpoints answer with `ToOk`/`ToCreated`/`ToNoContent`/`ToResult` and override through `Problems` (#214)

Amendment decided 2026-12-21: `Match` names `success:` / `failure:`, one argument per line (MOD0108); a blank line after a guard clause (MOD0902); at most 120 columns (MOD0903) (#213)

Amendment decided 2026-12-27: an error returns without a cast, `result.Failure` passes one on, MOD0109 guards the union (#540)

## Context
- ADR-0002 names `Result`, `Result<T>`, `Result<T, TError>` and union errors, not the API.
- Owner requirement: an error must be impossible to ignore.
- Verified on SDK 11.0.101 (C# 15): `union U(A, B)` is a struct implementing `System.Runtime.CompilerServices.IUnion` (`object? Value`); `default(U).Value` is null; case → union is implicit.
- A missing switch-expression arm over a union is CS8509 (a warning); `_`/`var` arms and switch statements defeat it.
- Endpoints repeated the same error → status switch, and the status leaked into the domain (error summaries said "(422)"). The domain must not decide how a boundary (REST, GraphQL, import, messaging) answers (#15).
- C# allows one user-defined conversion per implicit conversion: case → union → `Result` does not chain (CS0029).
- A union body may declare an implicit operator from another union; its switch is checked for exhaustiveness.

## Decision
- Two readonly structs, `T` and `TError` `notnull`:

|Type|For|
|-|-|
|`Result<T, TError>`|Operation with a value|
|`Result<TError>`|Operation without a value (save, delete)|

- No untyped `Result` and no value-only `Result<T>`: every failure has a declared error type.
- Members: `IsSuccess`, `IsFailure`, `Value`, `Error`, `Failure`, `Match` (named `success:` / `failure:`, one per line), `Map`, `MapError`, value equality, `ToString`.
- Creation: implicit from a value, an error (`TError` or any `DomainError`), a `Failure`, or a marker from the static factories:

|Factory|Marker|Converts to|
|-|-|-|
|`Result.Ok()`|`Success`|`Result<TError>`|
|`Result.Ok(value)`|`Success<T>`|`Result<T, TError>`|
|`Result.Fail(error)`|`Failure<TError>`|both, exact `TError`|

- Markers exist because inference cannot see the target type, and because C# ignores user-defined conversions from interfaces (`Result.Ok<IReadOnlyList<X>>(list)`).
- An error returns as itself; the failure of another call returns as `Failure` (amendment 2026-12-27, #540):
```csharp
if (performance is null)
    return new PerformanceErrors.NotFound(performanceId);   // also when TError is a union

var set = performance.SetPriceList(priceList, hall);
if (set.IsFailure)
    return set.Failure;                                     // also to a union with more errors
```
- How: both result types convert from the base class `DomainError` and from `Failure` (the error without its union). The conversion finds the constructor of the union for the error type and keeps it per type; it looks into a union inside the union, and an error that is not listed throws `ArgumentException`.
- That error is a build error: MOD0109 compares the error, or every error of `other.Failure`, with the union of the result. So a new rule error still fails the build, in each handler that does not list it. MOD0110 (code fix) reports the old cast and a returned `other.Error`.
- An error typed as `DomainError`, or a `Failure` from a local, is MOD0109 too: its type does not say which errors it can be.
- A union value outside a result (`MapError`, a function that maps errors) widens through an implicit operator in the body of the wider union, with an exhaustive switch; only where such a value exists:
```csharp
public static implicit operator SignUpError(CreateTenantError error) => error switch { … };
```
- Handlers return early (`if (x.IsFailure) return …`); no `Bind`/`Then`/`Ensure`, no async variants.
- Exhaustiveness: CS8509 is an error (`TreatWarningsAsErrors`); Moderato.Analyzers forbid what defeats it.
- Ignoring an error is a build error or an exception, never silent:

|Misuse|Outcome|
|-|-|
|Discarded result (statement or `_ =`), also of an awaited task|Analyzer error, keyed on `Moderato.Results.MustUseAttribute` on the type|
|`_`, `var` or base-type arm, or switch statement, over a union|Analyzer error|
|An error, or `other.Failure`, that `TError` does not list|MOD0109 (error); `ArgumentException` when it runs|
|`Value` on a failure, `Error` or `Failure` on a success|`InvalidOperationException`|
|`default(Result<…>)` used|`InvalidOperationException` from every member but equality and `ToString`|
|`null` or `default(SomeUnion)` as error|`ArgumentNullException` / `ArgumentException` at creation|

- `DomainError(string Code)` (abstract record, code required) and `ConcurrencyConflictError` (`concurrency.conflict`) live in `Moderato.Results`.
- `DomainError.From(error)` reads any error, union case or nested union as `DomainError` (via `IUnion.Value`) for generic code: ProblemDetails, logging.

### Error kinds (amendment 2026-12-16, #15)
- Six boundary-free abstract records in `Moderato.Results` derive from `DomainError`; every specific error derives from exactly one (MOD0107, test projects exempt):

|Kind|Meaning|`problems.From`|`MessageOutcome.From`|
|-|-|-|-|
|`NotFoundError`|The object of the operation is missing, or hidden by authorization (other tenant, not the caller's)|404|Reject|
|`InvalidReferenceError`|An object the input refers to is missing or hidden|422|Reject|
|`StateConflictError`|The object's current state does not allow the operation|409|Reject|
|`RuleViolationError`|A business rule forbids the operation|422|Reject|
|`InvalidError`|A value is not valid|400|Reject|
|`ConcurrencyError`|Changed since read (`ConcurrencyConflictError`, `StaleVersionError`)|409 (`StaleVersionError` 412)|Retry (`StaleVersionError`: Reject)|

- Specific errors stay named records with domain identity (`AccountClosedError(AccountId)`), never request field names; the boundary maps fields (`problems.Validation(e, nameof(Request.Name))`, a GraphQL path, an import column).
- `IProblemFactory.From(error)` maps kind → status; `MessageOutcome.From(error)` maps kind → retry or reject (`StaleVersionError` rejects: a retry reads the same expected version). An error without a kind throws `ArgumentException`.
- An endpoint answers in one expression (amendment 2026-12-20, #214): `handler.HandleAsync(...).ToOk()` / `.ToCreated("GetAccount", ok => new { accountId = ok.AccountId })` / `.ToNoContent()` / `.ToResult(ok => ...)`; an error maps by kind unless the `error` override answers it. `Problems.From/Validation/Create` are `IProblemFactory` as results that resolve the factory when written, so the endpoint needs no factory parameter.
- The override switches single errors and maps the rest by kind; MOD0103 allows a catch-all arm only when it calls a `From` method (`Problems`, `IProblemFactory`, `MessageOutcome`):
```csharp
error => error switch
{
    InvalidAccountNameError e => Problems.Validation(e, nameof(OpenAccountRequest.Name)),
    _ => Problems.From(error),
}
```
- Scope: kinds only (A). Module-level overrides of the kind → status map (C) come later, per-error boundary maps (B) only if a real case needs them.
- Results and unions are never serialised. ProblemDetails is the only wire shape of an error; serialising a result throws (its getters throw).

## Rejected
|Alternative|Why|
|-|-|
|Untyped `Result` / value-only `Result<T>`|A failure without a declared error type cannot be mapped exhaustively|
|Class-based results|Allocation per call; `null` result is a third state the compiler cannot rule out|
|`default` = success (or failure)|An uninitialised field or array slot would pass silently|
|`closed` hierarchies (`closed record OpenAccountError`, cases derive from it)|An error belongs to several sets (`MaxAccountsReachedError` in the rule and the use-case error); single inheritance forces wrapper records per set; unions compose existing types|
|Chained implicit conversions (case → union → Result)|Not expressible in C#: one user-defined conversion per conversion|
|Per-case conversion operators on `Result`|Generic types cannot enumerate union cases; one operator from the base class `DomainError` can (#540)|
|One cast per return (the original decision)|312 casts that repeat what the signature says (#540)|
|`return new(error)`, `return Result.Fail(error)`|Longer than the error itself, and say nothing more|
|`Bind`, `Ensure`, async `Match`/`Map`|Not needed by the handler style; lambda chains hide the early return|
|Inline switch per handler to widen|Repeated per handler; the operator is one exhaustive place; after `x is { } y` on a nullable union CA1508 flags every arm (#32)|
|`TryGetValue`-style API|Easy to ignore the `false` branch|
|Status per error in every endpoint (exhaustive switch, the original decision)|Repeats the same mapping per endpoint; the domain's status hints leak; a new error kind is mapped once in `From`|
|Status or HTTP knowledge on the error (attribute, property)|The domain would decide how a boundary answers; GraphQL, imports and messaging answer differently|
|Kinds enforced by a `private protected` `DomainError` constructor|Compile error "inaccessible constructor" explains nothing; the analyzer names the kinds and links here|
|Per-error boundary maps (B) and module overrides (C) now|Not needed yet; kinds cover Banking, the template and Ticketing|

## Consequences
- The compiler accepts any `DomainError` where a result is expected; without Moderato.Analyzers a wrong one shows only when it runs.
- The first failure of each error type costs one reflection lookup; after that a dictionary read and a constructor call.
- `DomainError` itself is no `TError` (MOD0105): its two conversions would be ambiguous.
- Every `union` trips CA1815 (equality) and CA2225 (named alternate for the widening operator) under `AnalysisLevel latest-all`: Moderato.Analyzers suppress both for unions (DiagnosticSuppressor).
- Tests read a union error with `result.Error.Value` and `Assert.IsType<TCase>`.
- Choosing the kind is a domain decision per error (`AccountClosedError` is a `StateConflictError`: 409, not 422); a wrong kind shows as a wrong status in the endpoint's integration test.
- A catch-all `_ => Problems.From(error)` gives up exhaustiveness for the overrides: a new error that needs a field mapping falls back to its kind (400 without a field) until the endpoint adds an arm.
- A test that calls an operation for its side effects asserts on the result instead of discarding it.
- Skills and ADR-0002 drop `Result` / `Result<T>`.
