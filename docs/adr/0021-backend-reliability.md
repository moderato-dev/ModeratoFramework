# ADR-0021: Reliability: transactions, idempotency, retry and backoff

Accepted · backend · 2026-12-10

Amended 2026-12-24: one `SaveChanges` per use case is checked (#24); so are repeatable effects of message handlers and jobs, and the key on creates (#51)

## Context
- Every hop can fail or repeat: HTTP clients retry, relays crash between send and mark, brokers redeliver, jobs rerun.
- Exactly-once delivery does not exist across a network; effects must be exactly-once, so every receiver is idempotent.
- Modules may later get their own databases (ADR-0001): no distributed transactions.
- Errors are never dropped silently (ADR-0002); retries never hammer a failing dependency.

## Decision
### Transaction boundary
- One use case = one `SaveChanges` of the module's DbContext: aggregate + outbox rows + audit records + inbox row + idempotency record commit together.
- Never a transaction across modules. Cross-module synchronous calls are read-only; changes in another module happen through an integration event.
- Side effects outside the database (mail, external APIs) run in a subscriber or job, never before the commit.

### Rules and where they are enforced
|Rule|Enforced by|Proven by|
|-|-|-|
|One `SaveChanges` per use case|MOD0405 (two saves on one path), `HandlersWriteThroughOneRepository()`; a created aggregate joins the save with `AddAggregate`|`SavingOncePerUseCase`, `HandlersAndRepositories`|
|A repeated side effect at an external service has one effect: `MessageId` (or a key of the aggregate) as idempotency key where the provider supports it|MOD0602 (a key that is new per run, a job without a deduplication key); review for keys made in an adapter|`RepeatingAnEffect`|
|Outbox row in the caller's transaction; nothing sent before commit|`IOutbox` → `IOutboxStore.Append` (EF outbox)|`OutboxStoreContract`; EF outbox tests|
|Marked sent only after the transport confirmed; crash ⇒ resend (at least once)|`OutboxRelay`|`RelayingTheOutbox`, `FlowingFromAggregateToSubscribers`|
|Lease per batch: no double send in the happy path; lease expiry = takeover|`IOutboxStore.LeaseBatchAsync`|`OutboxStoreContract` (concurrent relays, takeover)|
|Backoff per message: `min(max, base·factor^(n-1))·(1−jitter·rnd)`; dead letter after `MaxAttempts` with the last error|`OutboxRelay`, `OutboxRelayOptions` (validated on start)|`RelayingTheOutbox`, `RunningTheRelayInTheBackground`|
|Commit nudges the relay; polling is the safety net|`IOutboxSignal` (stores call it after commit)|`RunningTheRelayInTheBackground`|
|Consumer dedupes on `MessageId` per subscription; inbox row commits with the handler's save|`MessagePump` + `IInboxStore`|`InboxStoreContract`, `MessageTransportContract`, `PumpingAMessage`|
|A create requires an `Idempotency-Key`|MOD0804|`WritingThroughAnEndpoint`|
|HTTP `Idempotency-Key`: key + request hash + response stored in the same transaction; replay ⇒ same response; same key, other body ⇒ 422; in flight ⇒ 409|`Moderato.AspNetCore.Idempotency`|Its tests|
|Outbound HTTP: `Microsoft.Extensions.Http.Resilience` (timeout, retry with backoff + jitter only for idempotent calls or with an idempotency key, circuit breaker); never Polly directly|`Moderato.Http`|Its tests|
|Jobs are idempotent; retry policy in the abstraction|`Moderato.Jobs.Abstractions` (ADR-0020)|Jobs tests|
|Graceful shutdown: the batch in flight finishes; the shutdown timeout cancels it; leases expire|`OutboxRelayService`|`RunningTheRelayInTheBackground`|

### Consumer failure classes
|Class|Signal|Result|
|-|-|-|
|Done|`MessageOutcome.Handled`|Inbox row; redelivery = `Duplicate`, skipped|
|Retryable business outcome|`MessageOutcome.Retry(error)` (`ConcurrencyConflictError`)|Reload and run again in a fresh scope, `MaxHandlerAttempts` (3); then an exception|
|Transient|Any exception|Redelivered with backoff; dead letter after `MaxAttempts`|
|Permanent|`MessageOutcome.Reject(error)`, unreadable body, no handler|Dead letter at once with the reason; never retried|

- Why an outcome type, not `Task` + exceptions: a retryable conflict and a "never succeeds" are business results; as a `[MustUse]` value the analyzer (MOD0101) makes ignoring them a build error, and `saved.Match(() => MessageOutcome.Handled, MessageOutcome.Retry)` keeps handlers one line.
- Dead letters are kept (outbox row with `retryAt = null`, or the broker's dead-letter queue), logged as errors and counted; the `outbox.dead_letters` and `outbox.backlog`/`oldest_age` gauges drive the alerts (azure-bicep `delivery.md`).

### Ordering
- Within a batch, messages with the same `PartitionKey` (aggregate ID) are sent in publish order; other keys may run concurrently.
- A retried message can arrive after later messages of its key. Handlers tolerate out-of-order and repeated delivery: compare the aggregate version or event time, upsert, ignore stale.

### Jobs
- Always idempotent (a job can run twice). Scheduling a job because of a change goes outbox → integration event → subscriber → schedule: the scheduler is not part of the module's transaction.
- The retry policy (attempts, backoff, jitter) is part of the job abstraction; implemented under ADR-0020.

## Rejected
|Alternative|Why|
|-|-|
|Distributed transactions (DTC, 2PC)|Not available across Azure SQL and Service Bus; couples modules|
|Publish directly after `SaveChanges`|A crash in between loses the event|
|Exactly-once delivery from the broker|Does not hold end to end; the inbox makes the effect exactly-once instead|
|Fixed retry interval, no jitter|Synchronised retries overload the recovering dependency|
|Infinite retries|A poison message blocks and burns resources; dead letter + alert instead|
|Polly directly|`Microsoft.Extensions.Http.Resilience` gives the same with telemetry and config (ADR-0006)|

## Consequences
- Every handler and job is written for "at least once, maybe out of order".
- Operators need a dead-letter view and replay (EF outbox: reset `retryAt`; broker: resubmit).
- Outbox storage decisions (`Moderato.EntityFrameworkCore.Outbox`): the outbox is a queue, so sent rows are deleted (small tables keep the lease query cheap, no cleanup job; history lives in the audit module, traces and the consumers' inboxes); dead letters stay until replayed. The order key is a HiLo sequence (`OutboxMessageSequence`, increment 100), not `IDENTITY`: SQL Server does not guarantee identity order inside one multi-row insert. Inbox rows are deleted by a per-module retention job, kept longer than a message can be redelivered (30 days in Banking). Audit records use the same outbox (ADR-0004).
- Retry defaults (1 s · 2 · 10 min · 20 attempts) ride out a broker outage of about 1.5–2 hours (jitter included) before dead-lettering; tune per host.
