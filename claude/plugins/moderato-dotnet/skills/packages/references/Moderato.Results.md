# Moderato.Results

Results for business operations: a value or a typed error, never ignored. `DomainError` base, the error kinds, `ConcurrencyConflictError` and `StaleVersionError`. BCL only.

## Install
1. `<PackageReference Include="Moderato.Results" />` (or via `Moderato.Layer.Domain` / `.Contracts` / `.Application`)
2. No registration.

## Types
|Type|Use|
|-|-|
|`Result<T, TError>`|Operation with a value (`Create`, `OpenAccount`, handler)|
|`Result<TError>`|Operation without a value (`SaveAsync`)|
|`Result.Ok()` · `Result.Ok(value)` · `Result.Fail(error)`|Markers `Success`, `Success<T>`, `Failure<TError>`; convert implicitly|
|`DomainError(string Code)`|Base record of every business error; code = translation key, not empty|
|`NotFound` · `InvalidReference` · `StateConflict` · `RuleViolation` · `Invalid` · `Concurrency`|Error kinds (abstract records, `protected Kind(string code)`): every specific error derives from one (MOD0107); a boundary maps the kind ([results-and-errors.md](../../dotnet-backend/references/results-and-errors.md#domain-errors))|
|`ConcurrencyConflictError`|`Concurrency`, `concurrency.conflict`, returned by repositories|
|`StaleVersionError(Expected, Actual)`|`Concurrency`, `concurrency.stale-version`, returned by a handler before it changes anything when the client's `If-Match` (`IfMatchVersion`) is not the current version|
|`DomainError.From(error)`|Any error or (nested) union case as `DomainError`: ProblemDetails, logging|
|`MustUseAttribute`|Marks the result types: the analyzer reports a discarded result|

Members: `IsSuccess`, `IsFailure`, `Value`, `Error`, `Match`, `Map`, `MapError`. No `Bind`/`Ensure`/async variants: handlers return early.

## Use
```csharp
// Errors: records of one kind each; TError is a union of them (ADR-0002, ADR-0018)
public sealed record InvalidAccountNameError(string Reason) : Invalid("accounts.name-invalid");
public union OpenAccountRuleError(MaxAccountsReachedError, CustomerBlockedError);
public union OpenAccountError(InvalidAccountNameError, CustomerNotFoundError,
    MaxAccountsReachedError, CustomerBlockedError, ConcurrencyConflictError)
{
    // Widening: exhaustive, so a new rule error fails the build here until it is added above.
    public static implicit operator OpenAccountError(OpenAccountRuleError error) => error switch
    {
        MaxAccountsReachedError e => e,
        CustomerBlockedError e => e,
    };
}

// A value or a single error converts implicitly
public static Result<AccountName, InvalidAccountNameError> Create(string? value)
{
    if (string.IsNullOrWhiteSpace(value)) return new InvalidAccountNameError("empty");
    return new AccountName(value.Trim());
}

// A union case needs one cast to its union
public Result<Account, OpenAccountRuleError> OpenAccount(AccountName name)
{
    if (isBlocked)
        return (OpenAccountRuleError)new CustomerBlockedError(CustomerId);
    return new Account(Guid.CreateVersion7(), name);
}

// No value
public async Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken)
{
    await Task.Yield();   // test double; real code: SaveChangesAsync, catch DbUpdateConcurrencyException
    if (conflict) return new ConcurrencyConflictError();
    return Result.Ok();
}

// Handler: check, return early with one cast
var opened = customer.OpenAccount(accountName.Value);
if (opened.IsFailure) return (OpenAccountError)opened.Error;   // widening operator

var saved = await repository.SaveAsync(customer, cancellationToken);
if (saved.IsFailure) return (OpenAccountError)saved.Error;

return new OpenAccountResponse(opened.Value.Id);

// Generic code reads the kind through DomainError.From (Moderato.AspNetCore.ProblemDetails: problems.From(error))
var kind = DomainError.From(error) switch
{
    NotFound => "missing",
    Concurrency => "retry",
    _ => "refused",
};
```

## Behaviour
|Case|Result|
|-|-|
|`Value` on a failure, `Error` on a success|`InvalidOperationException`|
|`default(Result<…>)`|Neither success nor failure: every member but equality and `ToString` throws|
|`null` error / `default(SomeUnion)` as error|`ArgumentNullException` / `ArgumentException` at creation|
|Value typed as an interface|C# skips user conversions from interfaces: `Result.Ok<IReadOnlyList<X>>(list)`|
|`Result.Fail(caseOfUnion)`|Does not infer the union: `Result.Fail((MyUnion)error)`|
|JSON serialisation|Throws (getters throw); ProblemDetails is the only wire shape|
|`ToString()`|`Ok(5)`, `Ok`, `Fail(CustomerNotFoundError { … })` (union unwrapped), `default`|
|Equality|By branch, value and error; `default == default`|

## Upgrade
- Error kinds (#15, breaking): an error deriving from `DomainError` directly fails the build (MOD0107). Replace `: DomainError("x.y")` by the kind (`: RuleViolation("x.y")`); then endpoint switches may shrink to `problems.From(error)` and subscriber outcomes to `MessageOutcome.From`. Check the status: `StateConflict` answers 409 where an explicit 422 was written before.

## Rules
- [Results and errors](../../dotnet-backend/references/results-and-errors.md)
- [Example: domain](../../dotnet-backend/references/example-domain.md)
- [Example: handler and endpoint](../../dotnet-backend/references/example-application-api.md)
- ADR-0002 (result pattern), ADR-0018 (result API)
