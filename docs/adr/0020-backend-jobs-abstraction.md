# ADR-0020: Background jobs behind ports

Accepted · backend · 2026-12-10

Amendment decided 2026-12-16: job name as static member, jobs return an outcome (#22)

## Context
- Modules need delayed, recurring and per-tenant background work. Hosting differs: Hangfire in App Service/Container Apps, triggers on Functions (`architecture.md`); later perhaps Quartz.NET or TickerQ.
- Application code must never see the scheduler, and an adapter must be replaceable without touching it.
- Jobs cross a hop where the DI scope ends: tenant, user, culture, trace and audit scope must travel (`Moderato.Context`).
- Schedulers differ in retry, cron dialect, time zones, misfire and deduplication; the framework must define one behaviour.

## Decision
### Ports
- `Moderato.Jobs.Abstractions` (BCL and `Moderato.Results`), for application code: `IJob<TArgs>`, `JobOutcome`, `JobContext`, `IJobScheduler` (`EnqueueAsync`, `ScheduleAsync`, `CancelAsync`, `JobOptions`), `IRecurringJobs`, `JobSchedule`, `RecurringScope`, `JobRetryPolicy`.
- `Moderato.Jobs` (runtime core) implements those generic ports once. Adapters implement string-only ports: `IJobBackend` (enqueue at a time with an optional deduplication key, cancel) and `IRecurringJobBackend` (add-or-update, remove, list IDs), and call `IJobExecutor` (`ExecuteAsync` per attempt, `TriggerRecurringAsync` per occurrence) and nothing else.
- `JobEnvelope(Name, ArgsJson, Context, ScheduledFor)` and `RecurringJobDefinition(Id, JobName, ArgsJson, Cron, TimeZoneId, Scope)`: strings only, so an adapter's serializer never sees application types.
- Arguments: a small record with IDs only, System.Text.Json web defaults plus a converter per DI-registered `IIdCatalog`. Stored while pending: add properties, never rename.

### Registration
- Per module in `IModule.Install`: `services.AddJobs(Name, j => j.AddJob<TJob>(retryPolicy?).AddRecurring(TJob.Name, args, schedule, ianaZone, scope))`. One job per args type in the host. No scanning; typed closures, no reflection at execution.
- Job name as a forced static member (amendment, #22): `static abstract string Name` (`<module>.<kebab-name>`) on the non-generic base `IJob`; `IJob<TArgs> : IJob` implements a hidden static `Accept<TSelf>(IJobTypeVisitor)` that hands the job and its args type to the registration, so `AddJob<TJob>()` needs one type argument and no reflection. No magic string at registration, the same rule as `MessageType` on integration events (ADR-0019).
- Per host: `builder.AddModeratoJobs(j => j.UseInMemory())` (or `UseHangfire(…)`); exactly one adapter.

### Execution
- At-least-once: every job MUST be idempotent. The executor creates a new DI scope, restores the captured context, reads the arguments, runs the job in an `Activity` (`Moderato.Jobs`) that continues the captured trace, records metrics (executed, failed, retried, dead, duration) and logs.
- `IJobScheduler` is NOT transactional with the application database. Scheduling as a consequence of a state change goes outbox → integration event → subscriber → `ScheduleAsync`.
- Deduplication: optional `JobOptions.DeduplicationKey`, scoped by tenant and job name. While a job with the key is pending (scheduled, enqueued, running, waiting for a retry), scheduling again returns its ID and adds nothing; free again after success, death or cancel. Reason: subscribers are redelivered, and some jobs (mail) are expensive to repeat. Best effort; idempotency stays the guarantee.

### Retry: owned by the runtime
- Jobs return an outcome (amendment, #22): `Task<JobOutcome> ExecuteAsync(...)`, `[MustUse]`, the counterpart of `MessageOutcome`: `Succeeded`, `Retry(error)`, `Reject(error)`, `From(error)` by error kind (`ConcurrencyError` → retry, every other kind and `StaleVersionError` → reject). A business outcome is never an exception; `PermanentJobFailureException` is removed.
- `IJobExecutor.ExecuteAsync` returns a `JobAttemptOutcome` (renamed from `JobOutcome`, which is now the job's own result): `Succeeded`, `Retry(delay)`, `Dead(error)`, `Interrupted`. The adapter carries it out with native delayed execution, same job ID, attempt + 1; native automatic retry is disabled.
- Exception or returned `Retry(error)` → retry with exponential backoff and jitter (`JobRetryPolicy`; injectable random source); after `MaxAttempts` → dead, error kept (`"<code>: <error>"` for a returned error), logged, counted. Returned `Reject(error)`, unknown job name, unreadable arguments or context → dead at once. `default(JobOutcome)` is a bug: retried. Cancellation by the shutdown token → `Interrupted`: runs again with the same attempt.
- Why: one behaviour and one set of metrics for all adapters; Hangfire, Quartz, TickerQ and Service Bus retries differ (and Quartz has none).

### Recurring
- `JobSchedule`: 5-field cron (`*`, values, ranges, steps, lists, month/day names; not both day-of-month and day-of-week; no `?`, `L`, `W`, `#`, seconds) or `Every(interval)`, a clock-aligned interval that divides an hour or a day (so every adapter can express it as cron).
- Evaluated in an IANA zone (Windows IDs refused). DST: a skipped local time runs once at the end of the gap; a repeated local time runs once (first pass), except hour-`*` schedules, which run in both passes (elapsed time). Cronos (Hangfire) differs: it runs a step or range in the minute or hour field in both passes of the autumn overlap, also with a fixed hour (`*/30 2 * * *`, `Every(2 hours)`), where the runtime runs once; proven by `ComparingHangfiresCronWithTheRuntime`. So the Hangfire adapter does not use Hangfire's recurring jobs: it stores the definitions and the runtime evaluates them (`GetNextOccurrence`). Misfire: an occurrence after downtime runs once.
- Misfire: after downtime an occurrence runs once, not once per missed occurrence.
- Each occurrence enqueues the job: once in host scope, or once per tenant of `ITenantCatalog` (read at every occurrence) with that tenant in the context. Deduplication key per recurring job and tenant: no overlapping executions; a failing tenant retries alone.
- Declarations are applied at start by a hosted service: add-or-update all; remove stored recurring IDs whose module prefix belongs to a module with `AddJobs` in this host and that are no longer declared. Adapters without storage list nothing: nothing survived to remove. Run-time recurring jobs are not supported (removed at the next start).

### Adapters
- `Moderato.Jobs.InMemory`: complete, non-durable (jobs lost on restart), driven by `TimeProvider`; test API for flow tests; the first implementation of the shared contract tests (`tests/Shared/JobsContract`).
- `Moderato.Jobs.Hangfire`: against the same ports and contract tests. Hangfire core (LGPL-3.0, free) only; Hangfire Pro is not used (ADR-0006).

|Port|Hangfire|Quartz.NET|TickerQ|Azure Functions (Service Bus + timer)|
|-|-|-|-|-|
|Enqueue / delayed|`Create` enqueued / `ScheduledState`|Job + `SimpleTrigger` at time|`TimeTicker` at `ExecutionTime`|Message / `ScheduledEnqueueTime`|
|Deduplication|Storage hash key → job ID, freed by a state filter|`JobKey` from the key (`CheckExists`)|Own table, unique key|Own table, unique key|
|Cancel|`Delete` if not processing|`DeleteJob` if not executing|Delete ticker|`CancelScheduledMessageAsync`; `false` once delivered|
|Retry outcome|Filter elects `ScheduledState(delay)`, `[AutomaticRetry(0)]`|Reschedule trigger, attempt in `JobDataMap`|Update ticker time, `Retries = 0`|Complete + resend scheduled, attempt property|
|Interrupted|Requeued on shutdown|`RequestsRecovery`|Re-run by ticker|Abandon (redelivered)|
|Recurring|`RecurringJob.AddOrUpdate` + `TimeZone`, misfire relaxed|`CronTrigger` (translated: seconds, `?`, day 1–7) + `InTimeZone`, fire-once misfire|Minute `CronTicker` evaluating `GetNextOccurrence`|Minute `TimerTrigger` evaluating `GetNextOccurrence`|
|Cron dialect|Cronos: superset, DST differs (proven) → core evaluator|Translated; else chained one-shot triggers|UTC only → core evaluator|NCRONTAB, UTC → core evaluator|

- Changes made so every column works: adapters implement string ports (not the generic ones); `Every` restricted to clock-aligned intervals; day-of-month and day-of-week not both; `GetNextOccurrence` public for adapters without time-zone cron; `CancelAsync` may return `false` when the adapter can no longer cancel.

## Rejected
|Alternative|Why|
|-|-|
|Hangfire or Quartz APIs in application code|Locks every module to one scheduler; its serializer sees application types; no common retry, tenant or trace behaviour|
|`IHostedService` timers per module|No durability, retry, misfire or distribution; runs on every instance; per-module copies of the same code|
|Adapters implement `IJobScheduler` directly|Serialization, context capture and deduplication scoping duplicated per adapter|
|Exceptions for business outcomes (`PermanentJobFailureException`, throw on conflict)|Hides the error kind; differs from integration-event handlers, which return `MessageOutcome`; a conflict needs a retry, a missing record never succeeds|
|Name as a string argument of `AddJob`|A second place that repeats the name; the job class is the one home (as `MessageType` on the contract)|
|Adapters translate `JobRetryPolicy` to native retry|Behaviour and metrics differ per adapter; Quartz has no retry|
|Transactional enqueue (same DB transaction)|Ties the scheduler to the application database; the outbox already gives atomicity|
|Third-party cron parser (Cronos, NCrontab)|New dependency for ~200 lines; we need our own DST and dialect rules anyway (ADR-0006)|

## Consequences
- Application code references only `IJobScheduler`, `IJob<TArgs>`, `JobOutcome` and its args record; switching adapter is a host change.
- Every adapter links the shared contract tests; a new adapter is done when they pass.
- Jobs need idempotent handlers and stable argument records; reviews check both.
- Run-time-defined recurring jobs (per-tenant schedules) need a later decision.
