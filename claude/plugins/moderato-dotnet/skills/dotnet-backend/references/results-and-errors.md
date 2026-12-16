# Results and errors

## Result (ADR-0002, ADR-0018)
- `Result<T, TError>` (with value) and `Result<TError>` (without); `TError` = C# 15 `union` of the operation's errors → compiler-checked exhaustive `switch`. No untyped `Result`.
- Create: `Result.Ok()`, `Result.Ok(value)`, `Result.Fail(error)`, or return the value / a single error type directly. A union case needs **one cast** to its union: `return (OpenAccountError)new CustomerNotFoundError(id);`.
- Never discard a result (MOD0101 = build error; MOD0103 forbids `_` arms). Check `IsFailure`, return early; `Match` for the final mapping.
- Expected failure (rule, external 404) → result. Unexpected (bug, unreachable after retries) → exception → generic 500.

## Unions: rule union and use-case union
<!-- snippet: open-account-rule-error open-account-error -->
```csharp
// Banking.Domain.Shared/Accounts/OpenAccountRuleError.cs — the aggregate's rules.
public union OpenAccountRuleError(CustomerBlockedError, MaxAccountsReachedError);

// Banking.Domain.Shared/Accounts/OpenAccountError.cs — the use case: rule errors + edge errors; a new account cannot conflict.
public union OpenAccountError(InvalidAccountNameError, CustomerNotFoundError, CustomerBlockedError, MaxAccountsReachedError)
{
    // Widening: a new rule error fails the build here until it is added above.
    public static implicit operator OpenAccountError(OpenAccountRuleError error) => error switch
    {
        CustomerBlockedError e => e,
        MaxAccountsReachedError e => e,
    };
}
```
- Handler: `if (opened.IsFailure) return (OpenAccountError)opened.Error;` (the widening operator); other errors: `(OpenAccountError)name.Error`.
- Union → union only through the widening operator, never an inline `switch` in a handler: after `x is { } broken` on a nullable union, CA1508 calls every inline arm "always true" (a false positive); `return (OpenAccountError)broken;` is clean.
- Add `ConcurrencyConflictError` to a union only when the use case saves an existing aggregate; a use case that creates cannot conflict (`OpenAccountError` has none).

## Domain errors
- `sealed record X(...) : DomainError("<area>.<kebab-code>")`; code = translation key (`customers.blocked`); extra typed parameters (`Actual`, `Maximum`). A reason parameter is an enum.
- The localization generator derives keys and placeholders; `MODL0xx` build diagnostics fail on a missing key, wrong placeholder or invalid ICU ([localization skill](../../../../moderato-engineering/skills/localization/SKILL.md)); convention test: every error translated in every language.

## Framework errors
|Error|Code|Status|Use|
|-|-|-|-|
|`ConcurrencyConflictError`|`concurrency.conflict`|409|Repository `SaveAsync`: changed or deleted since loaded|
|`StaleVersionError(Expected, Actual)`|`concurrency.stale-version`|412|Handler, before changing anything: `If-Match` is not the current version|
|`PatchConflictError` / `InvalidPatchError`|`patch.conflict` / `patch.invalid`|409 / 400|`ApplyWithTests`|

Framework problem codes (`precondition.*`, `idempotency.*`, `tenancy.*`, `bff.*`, `patch.*`) are translated by `Moderato.AspNetCore.ProblemDetails` (en, nl, fr, de) when registered.

## Status codes
|Case|Status|
|-|-|
|OK / created / no content|200 / 201 + `Location` / 204|
|Request validation (shape, `Validation(e, field)`)|400|
|Unauthenticated / forbidden|401 / 403|
|Not found, or may not know it exists (other tenant)|404|
|Conflict (save conflict, PATCH `test` failed)|409|
|`If-Match` stale / missing|412 / 428|
|Business rule|422|
|Unexpected|500|

403 vs 404: existence sensitive → 404; otherwise 403.

## Problem Details (RFC 9457)
- Endpoint maps every error: `problems.Create(error, 422)` or `problems.Validation(error, nameof(Request.Name))` (`IProblemFactory`); `switch` over the union without `_` arm, `StatusCodes.*` constants.
- Business error adds `code`, `parameters`, `messageKey`, translated `detail` (`Accept-Language`), `traceId`.
```json
{"type":"https://docs.example.com/errors/accounts.max-reached","status":422,
 "detail":"A customer can have at most 5 open accounts.","code":"accounts.max-reached",
 "messageKey":"accounts.max-reached","parameters":{"actual":6,"maximum":5},"traceId":"00-…"}
```

## Leak prevention
- 500 = generic + `traceId` only; developer page only locally; never echo raw input. Tests run in environment `Testing` (production rules).
