# Results and errors

## Result
- `Result` · `Result<T>` · `Result<T, TError>`; `TError` = C# 15 `union` of the operation's errors → compiler-checked exhaustive `switch`.
- Expected failure (rule, external 404) → result. Unexpected (unreachable after retries, bug) → exception → generic 500.

```csharp
public union OpenAccountError(InvalidAccountNameError, CustomerNotFoundError,
    MaxAccountsReachedError, CustomerBlockedError, ConcurrencyConflictError);
```

## Domain errors
- `record X(...) : DomainError("area.code")`; code = translation key; extra typed parameters (`Actual`, `Maximum`).
- Generator derives keys and placeholders; convention test: docs + translation per code.

## Status codes
|Case|Status|
|-|-|
|OK / created / no content|200 / 201 + `Location` / 204|
|Request validation|400|
|Unauthenticated / forbidden|401 / 403|
|Not found, or may not know it exists (other tenant)|404|
|Conflict (concurrency, PATCH field)|409|
|ETag mismatch / `If-Match` missing|412 / 428|
|Business rule|422|
|Unexpected|500|

403 vs 404: existence sensitive → 404; otherwise 403.

## Problem Details (RFC 9457 + ASP.NET Core)
- Documented per endpoint in OpenAPI.
- Business error adds `code`, `parameters`, `messageKey`, translated `detail`; `type` links to the error docs.

```json
{"type":"https://docs.example.com/errors/accounts.max-reached","status":422,
 "detail":"A customer can have at most 5 accounts.","code":"accounts.max-reached",
 "messageKey":"accounts.max-reached","parameters":{"actual":6,"maximum":5},"traceId":"00-…"}
```

## Leak prevention
- 500 = generic + `traceId` only; developer page only locally; never echo raw input; pipeline check for leaks.
