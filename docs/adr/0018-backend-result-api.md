# ADR-0018: Result API

Accepted · backend · 2026-12-10 · amends ADR-0002

Amendment decided 2026-12-16: error kinds + `problems.From`, guard-clause return on its own line (#15, #16)

## Context
- ADR-0002 names `Result`, `Result<T>`, `Result<T, TError>` and union errors, not the API.
- Owner requirement: an error must be impossible to ignore.
- Verified on SDK 11.0.101 (C# 15): `union U(A, B)` is a struct implementing `System.Runtime.CompilerServices.IUnion` (`object? Value`); `default(U).Value` is null; case → union is implicit.
- A missing switch-expression arm over a union is CS8509 (a warning); `_`/`var` arms and switch statements defeat it.
- C# allows one user-defined conversion per implicit conversion: case → union → `Result` does not chain (CS0029).
- A union body may declare an implicit operator from another union; its switch is checked for exhaustiveness.

## Decision
- Two readonly structs, `T` and `TError` `notnull`:

|Type|For|
|-|-|
|`Result<T, TError>`|Operation with a value|
|`Result<TError>`|Operation without a value (save, delete)|

- No untyped `Result` and no value-only `Result<T>`: every failure has a declared error type.
- Members: `IsSuccess`, `IsFailure`, `Value`, `Error`, `Match`, `Map`, `MapError`, value equality, `ToString`.
- Creation: implicit from a value, an error, or a marker from the static factories:

|Factory|Marker|Converts to|
|-|-|-|
|`Result.Ok()`|`Success`|`Result<TError>`|
|`Result.Ok(value)`|`Success<T>`|`Result<T, TError>`|
|`Result.Fail(error)`|`Failure<TError>`|both, exact `TError`|

- Markers exist because inference cannot see the target type, and because C# ignores user-defined conversions from interfaces (`Result.Ok<IReadOnlyList<X>>(list)`).
- One-cast rule: a union case becomes a result with one cast to its union.
```csharp
return (OpenAccountRuleError)new CustomerBlockedError(CustomerId);   // case → union (cast) → Result (implicit)
return new InvalidAccountNameError("empty");                         // single error type: no cast
```
- Widening between unions: an implicit operator in the body of the wider (use-case) union, with an exhaustive switch.
```csharp
public union OpenAccountError(InvalidAccountNameError, CustomerNotFoundError,
    MaxAccountsReachedError, CustomerBlockedError, ConcurrencyConflictError)
{
    public static implicit operator OpenAccountError(OpenAccountRuleError error) => error switch
    {
        MaxAccountsReachedError e => e,
        CustomerBlockedError e => e,
    };
}
// handler
if (opened.IsFailure) return (OpenAccountError)opened.Error;
```
- A new rule error then fails the build in one place (the operator) instead of in every handler.
- Handlers return early (`if (x.IsFailure) return …`); no `Bind`/`Then`/`Ensure`, no async variants.
- Exhaustiveness: CS8509 is an error (`TreatWarningsAsErrors`); Moderato.Analyzers forbid what defeats it.
- Ignoring an error is a build error or an exception, never silent:

|Misuse|Outcome|
|-|-|
|Discarded result (statement or `_ =`), also of an awaited task|Analyzer error, keyed on `Moderato.Results.MustUseAttribute` on the type|
|`_`, `var` or base-type arm, or switch statement, over a union|Analyzer error|
|`Value` on a failure, `Error` on a success|`InvalidOperationException`|
|`default(Result<…>)` used|`InvalidOperationException` from every member but equality and `ToString`|
|`null` or `default(SomeUnion)` as error|`ArgumentNullException` / `ArgumentException` at creation|

- `DomainError(string Code)` (abstract record, code required) and `ConcurrencyConflictError` (`concurrency.conflict`) live in `Moderato.Results`.
- `DomainError.From(error)` reads any error, union case or nested union as `DomainError` (via `IUnion.Value`) for generic code: ProblemDetails, logging. Mapping to status codes stays an exhaustive switch.
- Results and unions are never serialised. ProblemDetails is the only wire shape of an error; serialising a result throws (its getters throw).

## Rejected
|Alternative|Why|
|-|-|
|Untyped `Result` / value-only `Result<T>`|A failure without a declared error type cannot be mapped exhaustively|
|Class-based results|Allocation per call; `null` result is a third state the compiler cannot rule out|
|`default` = success (or failure)|An uninitialised field or array slot would pass silently|
|`closed` hierarchies (`closed record OpenAccountError`, cases derive from it)|An error belongs to several sets (`MaxAccountsReachedError` in the rule and the use-case error); single inheritance forces wrapper records per set; unions compose existing types|
|Chained implicit conversions (case → Result)|Not expressible in C#: one user-defined conversion per conversion|
|Per-case conversion operators on `Result`|Generic types cannot enumerate union cases|
|`Bind`, `Ensure`, async `Match`/`Map`|Not needed by the handler style; lambda chains hide the early return|
|Inline switch per handler to widen|Repeated per handler; the operator is one exhaustive place; after `x is { } y` on a nullable union CA1508 flags every arm (#32)|
|`TryGetValue`-style API|Easy to ignore the `false` branch|

## Consequences
- Authors write one cast per union case; the compiler error (CS0029) points at the missing cast.
- Every `union` trips CA1815 (equality) and CA2225 (named alternate for the widening operator) under `AnalysisLevel latest-all`: Moderato.Analyzers suppress both for unions (DiagnosticSuppressor).
- Tests read a union error with `result.Error.Value` and `Assert.IsType<TCase>`.
- A test that calls an operation for its side effects asserts on the result instead of discarding it.
- Skills and ADR-0002 drop `Result` / `Result<T>`; handler example uses the widening operator.
