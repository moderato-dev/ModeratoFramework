# Moderato.Results

Results for business operations: a value or a typed error, never ignored. `DomainError` base, the error kinds, `ConcurrencyConflictError` and `StaleVersionError`. BCL only.

## Install
1. `<PackageReference Include="Moderato.Results" />` (or via `Moderato.Layer.Domain.Shared` / `.Domain` / `.Contracts` / `.Application`)
2. No registration.

## Types
|Type|Use|
|-|-|
|`Result<T, TError>`|Operation with a value (`Create`, `OpenAccount`, handler)|
|`Result<TError>`|Operation without a value (`SaveAsync`)|
|`Result.Ok()` · `Result.Ok(value)` · `Result.Fail(error)`|Markers `Success`, `Success<T>`, `Failure<TError>`; convert implicitly|
|`result.Failure`|`Failure`: the error without its union; converts to every result whose error type lists it: `return saved.Failure;`|
|`DomainError(string Code)`|Base record of every business error; code = translation key, not empty|
|`NotFoundError` · `InvalidReferenceError` · `StateConflictError` · `RuleViolationError` · `InvalidError` · `ConcurrencyError`|Error kinds (abstract records, `protected Kind(string code)`): every specific error derives from one (MOD0107); a boundary maps the kind ([results-and-errors.md](../../dotnet-backend/references/results-and-errors.md#domain-errors))|
|`ConcurrencyConflictError`|`ConcurrencyError`, `concurrency.conflict`, returned by repositories|
|`StaleVersionError(Expected, Actual)`|`ConcurrencyError`, `concurrency.stale-version`, returned by a handler before it changes anything when the client's `If-Match` (`IfMatchVersion`) is not the current version|
|`DomainError.From(error)`|Any error or (nested) union case as `DomainError`: ProblemDetails, logging|
|`MustUseAttribute`|Marks the result types: the analyzer reports a discarded result|

Members: `IsSuccess`, `IsFailure`, `Value`, `Error`, `Failure`, `Match`, `Map`, `MapError`. No `Bind`/`Ensure`/async variants: handlers return early.

## Use
```csharp
// Errors: records of one kind each, bundled per aggregate; TError is a union of them (ADR-0002, ADR-0018)
public static partial class AccountErrors
{
    public sealed record InvalidName(string Reason) : InvalidError("accounts.name-invalid");
    public sealed record MaxReached(int Actual, int Maximum) : RuleViolationError("accounts.max-reached");
}
public union OpenAccountRuleError(AccountErrors.MaxReached, CustomerErrors.Blocked);
public union OpenAccountError(AccountErrors.InvalidName, CustomerErrors.NotFound,
    AccountErrors.MaxReached, CustomerErrors.Blocked, ConcurrencyConflictError);

// A value converts implicitly, and so does an error
public static Result<AccountName, AccountErrors.InvalidName> Create(string? value)
{
    if (string.IsNullOrWhiteSpace(value))
        return new AccountErrors.InvalidName("empty");

    return new AccountName(value.Trim());
}

// Also to a union that lists it; an error that is not in the union is a build error (MOD0109)
public Result<Account, OpenAccountRuleError> OpenAccount(AccountName name)
{
    if (isBlocked)
        return new CustomerErrors.Blocked(CustomerId);

    return new Account(Guid.CreateVersion7(), name);
}

// No value
public async Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken)
{
    await Task.Yield();   // test double; real code: SaveChangesAsync, catch DbUpdateConcurrencyException
    if (conflict)
        return new ConcurrencyConflictError();

    return Result.Ok();
}

// Handler: check, return early; Failure also widens to a union with more errors
var opened = customer.OpenAccount(accountName.Value);
if (opened.IsFailure)
    return opened.Failure;

var saved = await repository.SaveAsync(customer, cancellationToken);
if (saved.IsFailure)
    return saved.Failure;

return new OpenAccountResponse(opened.Value.Id);

// Generic code reads the kind through DomainError.From (Moderato.AspNetCore.ProblemDetails: problems.From(error))
var kind = DomainError.From(error) switch
{
    NotFoundError => "missing",
    ConcurrencyError => "retry",
    _ => "refused",
};
```

## Behaviour
|Case|Result|
|-|-|
|`Value` on a failure, `Error` or `Failure` on a success|`InvalidOperationException`|
|`default(Result<…>)`|Neither success nor failure: every member but equality and `ToString` throws|
|`null` error / `default(SomeUnion)` as error|`ArgumentNullException` / `ArgumentException` at creation|
|Value typed as an interface|C# skips user conversions from interfaces: `Result.Ok<IReadOnlyList<X>>(list)`|
|Error or `Failure` that the error type does not list|Build error MOD0109; `ArgumentException` when it runs|
|Error typed as `DomainError`, or a `Failure` in a local|MOD0109: its errors are unknown. Return the specific error, or `saved.Failure` directly|
|`Result.Fail(caseOfUnion)`|Does not infer the union: return the error itself|
|JSON serialisation|Throws (getters throw); ProblemDetails is the only wire shape|
|`ToString()`|`Ok(5)`, `Ok`, `Fail(NotFound { … })` (union unwrapped), `default`|
|Equality|By branch, value and error; `default == default`|

## Upgrade
- Error kinds (#15) and errors without a cast (#540), breaking: [upgrade guide 0.1.0](../../../../moderato-engineering/skills/upgrade/versions/0.1.0.md).

## Rules
- [Results and errors](../../dotnet-backend/references/results-and-errors.md)
- [Example: domain](../../dotnet-backend/references/example-domain.md)
- [Example: handler and endpoint](../../dotnet-backend/references/example-application-api.md)
- ADR-0002 (result pattern), ADR-0018 (result API)
