# ADR-0025: Idempotency: one transaction, stored answers

Accepted · backend · 2026-12-11

Amendment decided 2026-12-16: Idempotency-Key per draft-09 (#30)

## Context
- Clients retry (timeouts, double clicks); a create must have one effect and the same answer (ADR-0021).
- The key record and the business change must not diverge: a crash between them either loses the key or the change.

## Decision
- `.RequireIdempotencyKey()` (`Idempotency-Key`, 1 to 255 visible ASCII). Scope = tenant + user + method and route pattern; a key is new after `Retention` (24 h).
- The module's store (`Moderato.EntityFrameworkCore.Idempotency`, keyed by module name) begins a transaction on the module's DbContext and inserts the pending row (`BeginAsync`); the handler's single `SaveChangesAsync` (aggregate, outbox rows, audit records) joins it; `CompleteAsync` writes the response onto the row and commits. A crash or lost connection rolls everything back: no lease and no pending expiry.
- Outcomes: same key and request hash → stored response, `Idempotent-Replayed: true`; other request → 422; first request still running (uncommitted claim, lock timeout 1 s) → 409 with `Retry-After`.
- Stored and replayed: 2xx (the effect happened) and the handler's final business answers 404, 410, 422 (nothing changed; a retry keeps its answer). Not stored, the transaction rolls back and a retry runs again: 400 (shape; the client may fix the body under the same key), 409/412/429 (transient conflicts), 5xx, anything else.
- The DbContext has no retrying execution strategy (`EnableRetryOnFailure`): it does not allow a user transaction; the client's retry with the same key is the retry.
- Outside Development the host fails to start when an idempotent `MapModules()` endpoint's module has no store; `AddInMemoryIdempotencyStore()` is for tests and development. Expired rows are deleted by the module's retention job.

## Rejected
|Alternative|Why|
|-|-|
|Key table written in a separate transaction|Crash window: key without effect, or effect without key|
|Cache (Redis) of responses|Not atomic with the database change|
|Store every answer including 409/412/5xx|A transient failure would stick to the key and the client could never succeed|
|Execution strategy with retries|Cannot wrap a user transaction|

## Consequences
- Handlers never commit or begin transactions; one `SaveChanges` per use case.
- Idempotency costs one extra row write and a read per request on keyed endpoints.
