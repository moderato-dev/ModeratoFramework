# Moderato.Jobs.Abstractions

What application code sees of background jobs: `IJob<TArgs>`, `IJobScheduler`, schedules and retry policies. BCL only; no scheduler types. The runtime is [Moderato.Jobs](Moderato.Jobs.md), adapters [Moderato.Jobs.InMemory](Moderato.Jobs.InMemory.md) and `Moderato.Jobs.Hangfire`.

## Install
1. `<PackageReference Include="Moderato.Jobs.Abstractions" />` (or via `Moderato.Layer.Application`)
2. No registration here: the module registers its jobs with `AddJobs`, the host the runtime ([Moderato.Jobs](Moderato.Jobs.md)).

## Use
```csharp
// Arguments: a small record with IDs only (stored as JSON while pending: add properties, never rename)
public sealed record SendReceiptArgs(OrderId OrderId);

// One job per arguments type; at-least-once, so idempotent: running it twice has the effect of running it once
public sealed class SendReceiptJob(IReceiptSender sender) : IJob<SendReceiptArgs>
{
    public Task ExecuteAsync(SendReceiptArgs args, JobContext context, CancellationToken cancellationToken) =>
        sender.SendOnceAsync(args.OrderId, cancellationToken);   // throw → retried; PermanentJobFailureException → dead
}

// Subscriber of an integration event (never from the handler that changes state: not transactional)
await scheduler.EnqueueAsync(new SendReceiptArgs(new OrderId(42)), cancellationToken);
await scheduler.ScheduleAsync(new SendReceiptArgs(new OrderId(42)), runAt, JobOptions.Deduplicate("order-42"), cancellationToken);
var isCancelled = await scheduler.CancelAsync(jobId, cancellationToken);

// Recurring (declared with AddRecurring in the module)
JobSchedule.Cron("0 9 * * MON-FRI");
JobSchedule.Every(TimeSpan.FromMinutes(5));                           // = "*/5 * * * *"
var next = schedule.GetNextOccurrence(after, TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels"));
```

|Type|Meaning|
|-|-|
|`IJob<TArgs>`|`ExecuteAsync(args, JobContext, ct)`: in a new DI scope with the scheduling scope's tenant, user, culture, trace and audit scope|
|`JobContext`|`JobId` (same for every attempt), `Name`, `Attempt` (from 1), `ScheduledFor`|
|`IJobScheduler`|`EnqueueAsync`, `ScheduleAsync(runAt)`, both with optional `JobOptions`, returning the job ID; `CancelAsync(jobId)` → `bool`|
|`JobOptions`|`DeduplicationKey` (≤ 200 characters); `JobOptions.Deduplicate(key)`, `JobOptions.Default`|
|`IRecurringJobs`|`AddOrUpdateAsync(id, args, schedule, ianaZone, scope)`, `RemoveAsync(id)`: the port the runtime applies declarations through|
|`JobSchedule`|`Cron(fiveField)`, `Every(interval)`, `Expression`, `GetNextOccurrence(after, zone)`|
|`RecurringScope`|`Host` (no tenant) or `PerTenant` (one job per tenant of `ITenantCatalog`, each with its tenant)|
|`JobRetryPolicy`|`MaxAttempts`, `InitialDelay`, `BackoffFactor`, `MaxDelay`, `Jitter`; `Default`, `None`; `GetRetryDelay(failedAttempt, random)`|
|`PermanentJobFailureException`|Thrown by a job: dead at once, no retry|

## Behaviour
|Case|Result|
|-|-|
|No job registered for the args type|`InvalidOperationException` when scheduling|
|`runAt` in the past|Runs as soon as possible, `ScheduledFor` = now|
|Same deduplication key while that job is pending (scheduled, running, waiting for a retry)|Nothing added, that job's ID returned, its run time kept; key scoped per tenant and job name|
|Key after the job succeeded, died or was cancelled|Accepted again|
|`CancelAsync` of a running, finished or unknown job|`false`; a running attempt is never interrupted|
|`JobRetryPolicy.Default`|10 attempts; 30 s, ×2, ≤ 1 h, ±20 % jitter (≈ 3 h in total); delay rounded to seconds|
|Invalid policy value (0 attempts, negative delay, factor < 1, jitter outside 0–1)|`ArgumentOutOfRangeException`|

## Schedules
|Case|Result|
|-|-|
|Cron fields|`minute hour day-of-month month day-of-week`; `*`, `5`, `1-5`, `*/15`, `10-50/10`, `50/5`, lists; `JAN`–`DEC`, `SUN`–`SAT`; Sunday = 0 or 7|
|Both day of month and day of week restricted; `?`, `L`, `W`, `#`, 6 fields; never occurring (`0 0 30 2 *`)|`ArgumentException`|
|`Every`|1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30 minutes or 1, 2, 3, 4, 6, 8, 12, 24 hours, aligned to the clock; else `ArgumentOutOfRangeException`|
|Local time skipped by DST (spring)|Runs once, at the end of the gap (02:30 → 03:00)|
|Local time repeated by DST (autumn)|Runs once, in the first pass; schedules with hour `*` (`*/30 * * * *`) run in both passes|
|`default(JobSchedule)`|`InvalidOperationException` on evaluation|

## Rules
- [Architecture: outbox and jobs](../../dotnet-backend/references/architecture.md)
- [Multitenancy: jobs](../../dotnet-backend/references/multitenancy.md)
- [Platform: time](../../dotnet-backend/references/platform.md)
- ADR-0020 (jobs behind ports), ADR-0006 (no cron library)
