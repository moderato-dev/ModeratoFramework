# Background jobs (ADR-0020)

Application code sees only `IJob<TArgs>`, `IJobScheduler`, `JobContext` and an args record. Package docs: [Moderato.Jobs](../../packages/references/Moderato.Jobs.md), [Abstractions](../../packages/references/Moderato.Jobs.Abstractions.md).

## A job
<!-- snippet: pay-welcome-bonus-args pay-welcome-bonus-job -->
```csharp
// Banking.Application/Accounts/PayWelcomeBonus/PayWelcomeBonusArgs.cs — args: IDs only, stored as JSON while pending: add properties, never rename.
public sealed record PayWelcomeBonusArgs(AccountId AccountId);

// Banking.Application/Accounts/PayWelcomeBonus/PayWelcomeBonusJob.cs
public sealed class PayWelcomeBonusJob(IAccountRepository accounts) : IJob<PayWelcomeBonusArgs>
{
    public const string Name = "banking.pay-welcome-bonus"; // <module>.<kebab-name>

    public async Task ExecuteAsync(PayWelcomeBonusArgs args, JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        var account = await accounts.GetAsync(args.AccountId, cancellationToken)
            ?? throw new PermanentJobFailureException($"Account {args.AccountId} no longer exists."); // dead at once
        if (account.IsWelcomeBonusPaid || account.IsClosed) return; // idempotent: runs at least once

        account.PayWelcomeBonus();
        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure) throw new InvalidOperationException($"Account {args.AccountId} changed while paying the welcome bonus; retrying."); // exception = retry with backoff
    }
}
```
- Always idempotent. Any exception retries with exponential backoff and jitter (default policy, `JobRetryPolicy`), then dead; `PermanentJobFailureException`, unknown job or unreadable args → dead at once.
- The executor runs it in a new scope with tenant, user, culture, trace and audit scope restored.
- A job that only queries and publishes may live in `Infrastructure.Database` next to the DbContext (`PublishDailyBalanceSummaryJob`).

## Schedule from an event subscriber, not from the use case
The scheduler is not transactional with the database. A job caused by a state change is scheduled by the subscriber of the integration event (`RecordAccountOpened`):
<!-- snippet: schedule-welcome-bonus -->
```csharp
// Banking.Application/Customers/PrimaryAccount/RecordAccountOpened.cs
await jobs.ScheduleAsync(
    new PayWelcomeBonusArgs(integrationEvent.AccountId), runAt,
    JobOptions.Deduplicate(integrationEvent.AccountId.ToString()), cancellationToken);
```
Deduplication key (scoped by tenant and job name): a redelivered event schedules once while the job is pending. Best effort; idempotency stays the guarantee.

## Register (per module, in `Install`)
<!-- snippet: module-jobs -->
```csharp
// Banking.Module/BankingModule.cs
services.AddJobs(Name, jobs => jobs
    .AddJob<PayWelcomeBonusJob, PayWelcomeBonusArgs>(PayWelcomeBonusJob.Name)
    .AddJob<PublishDailyBalanceSummaryJob, PublishDailyBalanceSummaryArgs>(PublishDailyBalanceSummaryJob.Name)
    .AddRecurring(PublishDailyBalanceSummaryJob.Name, new PublishDailyBalanceSummaryArgs(),
        JobSchedule.Cron("0 6 * * *"), PublishDailyBalanceSummaryJob.TimeZone, RecurringScope.PerTenant)
    .AddJob<PurgeExpiredRecordsJob, PurgeExpiredRecordsArgs>(PurgeExpiredRecordsJob.Name)
    .AddRecurring(PurgeExpiredRecordsJob.Name, new PurgeExpiredRecordsArgs(),
        JobSchedule.Every(TimeSpan.FromHours(1)), PublishDailyBalanceSummaryJob.TimeZone, RecurringScope.Host));
```
- One job per args type in the host. Recurring: 5-field cron or `Every` (clock-aligned: divides an hour or a day), IANA zone, `RecurringScope.Host` (once) or `PerTenant` (once per tenant of `ITenantCatalog`, tenant in the context; no overlap per tenant, a failing tenant retries alone).
- Misfire: after downtime an occurrence runs once. DST: the runtime evaluates every schedule (`GetNextOccurrence`), also on Hangfire: Hangfire's own recurring jobs (Cronos) run step schedules twice in the autumn overlap, so the adapter does not use them (ADR-0020).
- Declarations are applied at start; recurring IDs of this module no longer declared are removed. No run-time recurring jobs.

## Host adapter (a configuration choice)
`builder.AddModeratoJobs(jobs => …)`: `UseInMemory()` (default: tests, local, non-durable; `Host:IsJobsWorkerEnabled=false` stops the worker) or `UseHangfire("Jobs")` (durable; `HangfireJobsSchema.InstallAsync` in the `migrate` command). Exactly one.

## Tests
`BankingApi.Jobs` (`InMemoryJobs`) + `api.Time` (fake clock): `await api.Jobs.AdvanceAsync(TimeSpan.FromDays(7), api.Time.Advance, ct)` runs due jobs ([example-tests.md](example-tests.md)).
