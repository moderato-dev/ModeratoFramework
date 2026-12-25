# Moderato.Jobs.Abstractions

What application code sees of background jobs: `IJob<TArgs>`, `JobOutcome`, `IJobScheduler`, schedules and retry policies. BCL and `Moderato.Results` only; no scheduler types. The runtime is [Moderato.Jobs](Moderato.Jobs.md), adapters [Moderato.Jobs.InMemory](Moderato.Jobs.InMemory.md) and `Moderato.Jobs.Hangfire`.

## Install
1. `<PackageReference Include="Moderato.Jobs.Abstractions" />` (or via `Moderato.Layer.Application`)
2. No registration here: the module registers its jobs with `AddJobs`, the host the runtime ([Moderato.Jobs](Moderato.Jobs.md)).

## Use
```csharp
// Arguments: a small record with IDs only (stored as JSON while pending: add properties, never rename)
public sealed record SendReceiptArgs(OrderId OrderId);

// One job per arguments type; at-least-once, so idempotent: running it twice has the effect of running it once
public sealed class SendReceiptJob(
    IReceiptSender sender
) : IJob<SendReceiptArgs>
{
    public static string Name => "shop.send-receipt";   // <module>.<kebab-name>; AddJob<SendReceiptJob>() reads it

    public async Task<JobOutcome> ExecuteAsync(SendReceiptArgs args, JobContext context, CancellationToken cancellationToken)
    {
        var sent = await sender.SendOnceAsync(args.OrderId, cancellationToken);   // throw → retried with backoff

        return sent.Match(
            success: () => JobOutcome.Succeeded,
            failure: JobOutcome.From   // ConcurrencyError → retry; other kinds → dead
        );
    }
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
|`IJob<TArgs>`|`static Name` (`<module>.<kebab-name>`, from the base `IJob`) and `Task<JobOutcome> ExecuteAsync(args, JobContext, ct)`: in a new DI scope with the scheduling scope's tenant, user, culture, trace and audit scope|
|`JobOutcome` (`[MustUse]`)|`Succeeded`; `From(error)` by kind (`ConcurrencyError` → `Retry`, every other kind and `StaleVersionError` → `Reject`), as `MessageOutcome.From`; `Retry(error)`: attempt failed, retried after the backoff, dead after `MaxAttempts`; `Reject(error)`: dead at once. `default` = no outcome: a bug, retried|
|One job, one args type|A class implementing `IJob<A>` and `IJob<B>` does not compile (CS8705: two `Accept` implementations); a hand-written `IJob.Accept` that hands over another job, none or twice fails `AddJob`|
|`IJobTypeVisitor`|Plumbing: `IJob.Accept<TSelf>` hands job and args type to `AddJob<TJob>()` without reflection; implemented by the runtime|
|`JobContext`|`JobId` (same for every attempt), `Name`, `Attempt` (from 1), `ScheduledFor`|
|`IJobScheduler`|`EnqueueAsync`, `ScheduleAsync(runAt)`, both with optional `JobOptions`, returning the job ID; `CancelAsync(jobId)` → `bool`|
|`IDeadJobs`|Operator tooling, one per adapter: `ListAsync(take)` → `DeadJobEntry(Id, Type, At, Error, Attempts, Source, TenantId)` without arguments; `GetContentAsync(id)` separately (own permission); `ReplayAsync` (first attempt again, in the tenant of the job) and `DiscardAsync` → `bool`: true for the one caller that handled it. Contract: `DeadJobsContract`|
|`IJobRegistry`|`JobNames`: the jobs the host's modules registered (convention tests, tools, the messaging start-up check); registered by `AddModeratoJobs`|
|`JobOptions`|`DeduplicationKey` (≤ 200 characters); `JobOptions.Deduplicate(key)`, `JobOptions.Default`|
|`JobSchedule`|`Cron(fiveField)`, `Every(interval)`, `Expression`, `GetNextOccurrence(after, zone)`|
|`RecurringScope`|`Host` (no tenant) or `PerTenant` (one job per tenant of `ITenantCatalog`, each with its tenant)|
|`JobRetryPolicy`|`MaxAttempts`, `InitialDelay`, `BackoffFactor`, `MaxDelay`, `Jitter`; `Default`, `None`; `GetRetryDelay(failedAttempt, random)`|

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
