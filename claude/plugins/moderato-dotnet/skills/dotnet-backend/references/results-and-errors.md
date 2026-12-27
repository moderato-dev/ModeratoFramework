# Results and errors

## Result (ADR-0002, ADR-0018)
- `Result<T, TError>` (with value) and `Result<TError>` (without); `TError` = C# 15 `union` of the operation's errors → compiler-checked exhaustive `switch`. No untyped `Result`.
- Create: `Result.Ok()`, `Result.Ok(value)`, `Result.Fail(error)`, or return the value or the error itself: `return new CustomerErrors.NotFound(id);`, no cast to the union (MOD0110). An error the union does not list is a build error (MOD0109).
- Never discard a result (MOD0101 = build error; MOD0103 forbids `_` arms, except `_ => Problems.From(error)` / `MessageOutcome.From(error)`). Check `IsFailure`, return early; `Match` for the final mapping.
- Expected failure (rule, external 404) → result. Unexpected (bug, unreachable after retries) → exception → generic 500.

## Unions: rule union and use-case union
<!-- snippet: open-account-rule-error open-account-error -->
```csharp
// Banking.Domain.Shared/Accounts/Errors/OpenAccountRuleError.cs — the aggregate's rules.
public union OpenAccountRuleError(CustomerErrors.Blocked, AccountErrors.MaxReached);

// Banking.Domain.Shared/Accounts/Errors/OpenAccountError.cs — the use case: rule errors + edge errors; a new account cannot conflict.
public union OpenAccountError(
    AccountErrors.InvalidName,
    CustomerErrors.NotFound,
    CustomerErrors.Blocked,
    AccountErrors.MaxReached);
```
- Pass on the error of another call: `if (opened.IsFailure)` + newline + `return opened.Failure;`. It widens from the rule union to the use-case union; a new rule error fails the build there until the use-case union lists it (MOD0109).
- A union value that is not in a result (`MapError(error => …)`, a nullable union) widens through an implicit operator in the body of the wider union, with an exhaustive `switch`: `public static implicit operator SignUpError(CreateTenantError error) => error switch { … };`. Write it only for such a use, never an inline `switch` in a handler: after `x is { } broken` on a nullable union, CA1508 calls every inline arm "always true" (a false positive).
- "No error" as a nullable union (`OpenAccountRuleError?`): `if (isAllowed)` + newline + `return null;`, then `return new CustomerErrors.Blocked(id);`. Never `isAllowed ? null : new CustomerErrors.Blocked(id)` (CS8604): the `null` becomes a union around nothing, so `HasValue` is true; `!` hides that bug. In an expression, cast the case to the nullable union: `isAllowed ? null : (OpenAccountRuleError?)new CustomerErrors.Blocked(id)`.
- Add `ConcurrencyConflictError` to a union only when the use case saves an existing aggregate; a use case that creates cannot conflict (`OpenAccountError` has none). It can violate a unique index: repository `AddAsync` returns that error ([data-access.md](data-access.md#repositories)).

## Domain errors
- Bundled per aggregate: `public static partial class OrderErrors { public sealed record NotFound(OrderId OrderId) : NotFoundError("orders.not-found"); }`, used as `new OrderErrors.NotFound(id)`; names are short (no aggregate prefix, no `Error` suffix) and cannot clash across aggregates. MODS0003 suppresses CA1034 on them; `FoldersFollowTheAggregate` lists an error outside an `*Errors` class. Use-case unions stay top-level (`PlaceOrderError`). `partial`: the feature template adds its placeholder error as a part (`OrderErrors.CancelOrder.cs`); move real errors into `OrderErrors.cs`.
- `sealed record X(...) : <Kind>("<area>.<kebab-code>")`; code = translation key (`customers.blocked`); extra typed parameters (`Actual`, `Maximum`). A reason parameter is an enum.
- Every error derives from one error kind (MOD0107). The kind says what went wrong in domain terms; the boundary decides the answer. Parameters carry domain identity (`AccountId`), never request field names.

|Kind|When|`Problems.From`|`MessageOutcome.From`|
|-|-|-|-|
|`NotFoundError`|The object of the operation is missing, or the caller may not know it (authorization, other tenant)|404|Reject|
|`InvalidReferenceError`|An object the input refers to is missing or hidden|422|Reject|
|`StateConflictError`|The object's state does not allow it (closed, not pending)|409|Reject|
|`RuleViolationError`|A business rule forbids it (limit, policy)|422|Reject|
|`InvalidError`|A value is not valid (the boundary names the field)|400|Reject|
|`ConcurrencyError`|Changed since read: `ConcurrencyConflictError`, `StaleVersionError`|409 (`StaleVersionError` 412)|Retry (`StaleVersionError`: Reject)|
- The localization generator derives keys and placeholders; `MODL0xx` build diagnostics fail on a missing key, wrong placeholder or invalid ICU ([localization skill](../../../../moderato-engineering/skills/localization/SKILL.md)); convention test: every error translated in every language.

## Framework errors
|Error|Kind|Code|Status|Use|
|-|-|-|-|-|
|`ConcurrencyConflictError`|`ConcurrencyError`|`concurrency.conflict`|409|Repository `SaveAsync`: changed or deleted since loaded|
|`StaleVersionError(Expected, Actual)`|`ConcurrencyError`|`concurrency.stale-version`|412|Handler, before changing anything: `If-Match` is not the current version|
|`PatchConflictError` / `InvalidPatchError`|`StateConflictError` / `InvalidError`|`patch.conflict` / `patch.invalid`|409 / 400|`ApplyWithTests`|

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
- Endpoint answers in one expression; errors map by kind: `handler.HandleAsync(...).ToOk()` (200), `.ToCreated("GetAccount", ok => new { accountId = ok.AccountId })` (201 + `Location`), `.ToNoContent()` (204), `.ToResult(ok => TypedResults.Ok(ok).WithETag(ok.Version, context))` (any other success). Override single errors in the `error` argument, the rest by kind; the boundary names the field:
```csharp
.ToCreated("GetAccount", ok => new { accountId = ok.AccountId }, error => error switch
{
    AccountErrors.InvalidName e => Problems.Validation(e, nameof(OpenAccountRequest.Name)),   // 400 on the field
    _ => Problems.From(error),
})
```
- A business rule about a field names it too, and keeps its status; a form shows the message there and above the form. Two fields: `From(e, "A", "B")`; a list row: `$"{nameof(Request.Zones)}[{index}].{nameof(Zone.Name)}"`. A unique value taken, a limit on one amount: always name the field.
<!-- snippet: withdraw-errors -->
```csharp
// Banking.Api/Accounts/WithdrawEndpoint.cs
handler.HandleAsync(
    new WithdrawCommand(accountId, request),
    cancellationToken).ToOk(error => error switch
{
    AccountErrors.InvalidAmount e => Problems.Validation(e, nameof(MoneyRequest.Amount)),
    AccountErrors.WithdrawalLimitExceeded e => Problems.From(e, nameof(MoneyRequest.Amount)),
    _ => Problems.From(error),
}))
```
- Other overrides: `Problems.Create(e, StatusCodes.Status422UnprocessableEntity)` (e.g. a PATCH value the domain refuses). Keep `.ProducesProblem(...)` in step with the kinds the union holds.
- Business error adds `code`, `parameters`, `messageKey`, translated `detail` (`Accept-Language`), `traceId`; with a named field also `fieldErrors: [{ field, messageKey, parameters, detail }]`.
```json
{"type":"https://docs.example.com/errors/accounts.max-reached","status":422,
 "detail":"A customer can have at most 5 open accounts.","code":"accounts.max-reached",
 "messageKey":"accounts.max-reached","parameters":{"actual":6,"maximum":5},"traceId":"00-…"}
```

## Leak prevention
- 500 = generic + `traceId` only; developer page only locally; never echo raw input. Tests run in environment `Testing` (production rules).
