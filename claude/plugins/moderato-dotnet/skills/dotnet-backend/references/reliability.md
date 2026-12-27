# Reliability (ADR-0021)

Every hop can fail or repeat. Effects must be exactly-once; deliveries are at least once. Write handlers for that.

## Transaction boundary
- One use case = one `SaveChanges` of the module's DbContext: aggregate + outbox rows + audit records + inbox row + idempotency record commit together. Handlers never begin or commit transactions.
- A handler saves once: MOD0405 (a second save on any path, a loop included), `HandlersWriteThroughOneRepository()` (one repository, private methods included). A job may save per step.
- A use case that changes one aggregate and creates another: add the new one to its own repository (`orders.Add(order)` → `db.AddAggregate(order)`), then the one `seatings.SaveAsync(seating, ct)` stores both, events included (`db.DequeueEvents(seating)`). A conflict on the changed one stores neither. A repository has one `SaveAsync(aggregate, ct)`, never a second one for a special case. Handler: change first (`seating.Hold(...)`, return its error), then create with the outcome (`Order.Place(...)`). A change of a second existing aggregate: the module's own integration event ([messaging.md](messaging.md)).
- Never a transaction across modules. Cross-module calls are read-only; changes in another module go through an integration event. One exception: creating a tenant with its first admin and data (`ITenantCreator.CreateAsync(…, setUp)`, [multitenancy.md](multitenancy.md#sign-up)).
- Side effects outside the database (mail, external APIs, job scheduling) run in a subscriber or job, never before the commit. They can run twice: pass the external service an idempotency key ([integrations.md](integrations.md#errors-and-resilience)), a scheduled job a deduplication key; the same key on every run (MOD0602).

## Idempotency of HTTP requests
- `.RequireIdempotencyKey()`: the store claims the key in the request's transaction (`BeginAsync`), the handler's `SaveChanges` joins it, `CompleteAsync` stores the response and commits. Same key + same request → stored response, `Idempotent-Replayed: true`; other body → 422; in flight → 409.
- Store: `services.AddEntityFrameworkIdempotency<BankingDbContext>(BankingNames.Module)`, keyed per module; `IdempotencyTableScripts.CreateV2` in the first migration; a recurring job deletes expired rows (`DeleteExpiredIdempotencyRecordsAsync`).
- The DbContext must not use `EnableRetryOnFailure`; the client's retry with the same key is the retry. Outside Development the host fails to start when an idempotent endpoint's module has no store.
- Which answers are stored: [api.md](api.md#idempotency).

## Concurrency
|Where|Rule|
|-|-|
|Save|Version guard: `SaveAggregateAsync` → `ConcurrencyConflictError` (409)|
|Unique value taken at the same moment|`SaveErrors.OnUniqueIndex` → the module's `StateConflictError` (409)|
|Hard rule over several aggregates (no two performances overlap in a hall)|The aggregate that owns the rule guards it (the hall): load it first, then read the others and pass it in; the domain marks it (`Performance.Schedule(hall, …)` → `hall.ScheduleChanged()` → `MarkChanged()`). The one `SaveAsync(performance, ct)` raises its version too; its repository dispatches `db.DequeueEvents(performance)`. Of two saves at once the second is a `ConcurrencyConflictError` (409)|
|`If-Match` stale|Handler compares first → `StaleVersionError` (412)|
|Subscriber|`saved.Match(success: () => MessageOutcome.Handled, failure: MessageOutcome.From)` (`ConcurrencyError` → retry)|
|Job|Conflict → throw; the retry reloads|
|Business limit without a hard invariant (max accounts)|Aggregates stay separate; document the race, no customer-wide lock|

## Retry and backoff
- Outbox relay: `min(max, base·2^(n-1))·(1−jitter·rnd)`, dead letter after `MaxAttempts` (20 ≈ 1.5–2 h). Dead letters stay (replay: reset `RetryAt`); gauges `outbox.dead_letters`, `backlog`, `oldest_age` drive alerts.
- Jobs: [jobs.md](jobs.md). Outbound HTTP: `Moderato.Http` (resilience; retries only idempotent calls or calls with a key), never Polly directly.
- Infinite retries never: poison message → dead letter + alert.

## Ordering
- Messages with the same partition key (aggregate ID) are sent in publish order; a retried message may arrive after later ones. Compare version or event time, upsert, ignore stale.

## Tests (every receiver)
Same `Idempotency-Key` twice (one effect); two interleaved writes (one 409); an event delivered twice (`Duplicate`); a job run twice (one effect). See [example-tests.md](example-tests.md).
