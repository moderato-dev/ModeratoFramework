# ADR-0002: Result pattern with union errors

Accepted · backend · 2026-12-07

## Context
- Business failures are expected; exceptions hide them and are easy to forget.
- C# 15 (.NET 11) has `union` types with compiler-checked exhaustive switches.

## Decision
- Every business operation returns `Result<T, TError>` (with a value) or `Result<TError>` (without); `TError` is a `union` of its specific errors. The API is ADR-0018 (one explicit cast per return, widening operator in the use-case union, results never discarded).
- Errors: records deriving from `DomainError(string Code)`, extra typed parameters; code = translation key.
- Expected failure → result. Unexpected (unreachable after retries, bug) → exception → generic 500.
- Guards at the edge return results; inside the domain a violation throws.
- HTTP: 400 validation, 422 business rule, 404/409/403 where fitting, 412 for a stale `If-Match` (`StaleVersionError`) next to 409 for a save conflict (`ConcurrencyConflictError`); Problem Details with code, parameters, key, translated message.

## Rejected
|Alternative|Why|
|-|-|
|Exceptions for business failures|Hidden flow, easy to miss|
|One generic error type|Callers can't know what to handle|
|Result libraries (OneOf, ...)|Native `union` suffices|

## Consequences
- Exhaustive `switch` over a union: an unmapped error fails the build. Endpoints map by error kind (`problems.From`, ADR-0018 amendment).
