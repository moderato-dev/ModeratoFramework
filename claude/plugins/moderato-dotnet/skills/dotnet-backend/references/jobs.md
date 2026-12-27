# Background jobs (ADR-0020)

Application code sees only `IJob<TArgs>`, `JobOutcome`, `IJobScheduler`, `JobContext` and an args record. Package docs: [Moderato.Jobs](../../packages/references/Moderato.Jobs.md), [Abstractions](../../packages/references/Moderato.Jobs.Abstractions.md).

## A job
<!-- snippet: pay-welcome-bonus-args pay-welcome-bonus-job -->
```csharp
// Banking.Application/Accounts/Jobs/PayWelcomeBonusArgs.cs — args: IDs only, stored as JSON while pending: add properties, never rename.
public sealed record PayWelcomeBonusArgs(AccountId AccountId);

// Banking.Application/Accounts/Jobs/PayWelcomeBonusJob.cs
public sealed class PayWelcomeBonusJob(
    IAccountRepository accounts
) : IJob<PayWelcomeBonusArgs>
{
    public static string Name => "banking.pay-welcome-bonus";

    public async Task<JobOutcome> ExecuteAsync(
        PayWelcomeBonusArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        var account = await accounts.GetAsync(args.AccountId, cancellationToken);
        if (account is null)
            return JobOutcome.From(new AccountErrors.NotFound(args.AccountId));   // NotFoundError: dead at once

        if (account.IsWelcomeBonusPaid || account.IsClosed)
            return JobOutcome.Succeeded;   // idempotent: runs at least once

        account.PayWelcomeBonus();
        var saved = await accounts.SaveAsync(account, cancellationToken);

        return saved.Match(
            success: () => JobOutcome.Succeeded,
            failure: JobOutcome.From   // ConcurrencyError: retried after the backoff
        );
    }
}
```
- The name is a static member of the job (`<module>.<kebab-name>`, stored with pending jobs: never rename); `AddJob<TJob>()` reads it and the args type. One job class, one `IJob<TArgs>`: implementing two does not compile (CS8705).
- Business errors are returned, never thrown: `JobOutcome.From(error)` by kind (`ConcurrencyError` → retry after the backoff, every other kind → dead at once), as `MessageOutcome.From`. Never discard a `JobOutcome` (MOD0101).
- Always idempotent; a key made in a job or subscriber is the same on every run (MOD0602). An exception is transient: retried with exponential backoff and jitter (default policy, `JobRetryPolicy`), then dead; unknown job or unreadable args → dead at once.
- A dead job is listed, replayed (first attempt again, own tenant) or discarded through `IDeadJobs` ([Moderato.Modules.Platform](../../packages/references/Moderato.Modules.Platform.md)); so a replay runs the job again: idempotent, as above.
- The executor runs it in a new scope with tenant, culture, trace and audit scope restored, as system actor `system:job:<name>` with full rights within the tenant (ADR-0068). `ICurrentUser.UserId` is `null`, `TriggeredByUserId` is who planned it. So check the user's permission before planning the job. A job of a suspended tenant waits, without losing an attempt.
- A job that only queries and publishes may live in `Infrastructure.Database` next to the DbContext (`PublishDailyBalanceSummaryJob`).

## Schedule from an integration event, not from the use case
The scheduler is not transactional with the database. A job caused by a state change is scheduled when its integration event arrives: the use case publishes the event (with the due time), the module's timeout schedules the job (ADR-0041):
<!-- snippet: schedule-welcome-bonus -->
```csharp
// Banking.Module/BankingModule.cs — a timeout: no subscriber class; args, due time, correlation; on a dedicated Due event because AccountOpened already has its subscriber
.On<WelcomeBonusDueIntegrationEvent>().ScheduleTimeout<PayWelcomeBonusJob, PayWelcomeBonusArgs>(
    e => new(e.AccountId), e => e.DueAt, e => e.AccountId)
```
- `On<TEvent>().ScheduleTimeout<TJob, TArgs>(args, dueAt, correlation)` in the module's `AddMessaging`: wire name and job name come from the types; it is the module's one subscription to the event (listed in `IMessagingRegistry` with `TimeoutJob`). The job belongs to the module (`AddJobs`).
- One subscription per event (ADR-0041): for a second reaction to the same fact, publish a dedicated `…Due` event and schedule the timeout on it. A missing `IJobScheduler` or unregistered job fails the host start.
- Deduplication key `<job name>:<correlation>` (scoped by tenant): a redelivered event schedules once while the job is pending. Best effort; idempotency stays the guarantee. A later event that makes the timeout moot needs nothing: the job checks the state and returns `Succeeded`.
- A subscriber that also changes state schedules itself: `IJobScheduler.ScheduleAsync(args, runAt, JobOptions.Deduplicate(key), ct)` before its save.

## Register (per module, in `Install`)
<!-- snippet: module-jobs -->
```csharp
// Banking.Module/BankingModule.cs
services.AddJobs(Name, jobs => jobs
    .AddJob<PayWelcomeBonusJob>()
    .AddJob<ExpireTransferJob>()
    .AddJob<PublishDailyBalanceSummaryJob>()
    .AddRecurring(PublishDailyBalanceSummaryJob.Name, new PublishDailyBalanceSummaryArgs(),
        JobSchedule.Cron("0 6 * * *"), PublishDailyBalanceSummaryJob.TimeZone, RecurringScope.PerTenant)
    .AddJob<PurgeExpiredRecordsJob>()
    .AddRecurring(PurgeExpiredRecordsJob.Name, new PurgeExpiredRecordsArgs(),
        JobSchedule.Every(TimeSpan.FromHours(1)), PublishDailyBalanceSummaryJob.TimeZone, RecurringScope.Host));
```
- One job per args type in the host. Recurring: 5-field cron or `Every` (clock-aligned: divides an hour or a day), IANA zone, `RecurringScope.Host` (once) or `PerTenant` (once per tenant of `ITenantCatalog`, tenant in the context; no overlap per tenant, a failing tenant retries alone).
- `PerTenant` is one declaration, one recurring ID, one entry in the registry (no tenant on it), never one per tenant: at every occurrence the runtime reads `ITenantCatalog` and enqueues one job per tenant. A new tenant is in from the next occurrence.
- Misfire: after downtime an occurrence runs once. DST: the runtime evaluates every schedule (`GetNextOccurrence`), also on Hangfire: Hangfire's own recurring jobs (Cronos) run step schedules twice in the autumn overlap, so the adapter does not use them (ADR-0020).
- Declarations are applied at start; recurring IDs of this module no longer declared are removed. No run-time recurring jobs.

## Host adapter (chosen in code)
`builder.AddModeratoJobs(jobs => …)`: `UseInMemory()` (Development and Testing; non-durable; `Host:IsJobsWorkerEnabled=false` (`WebHostOptions`) stops the worker) or `UseHangfire("Jobs", fallbackName: "Default")` (durable; connection string `Jobs`, else `Default`; `HangfireJobsSchema.InstallAsync` in the app's Migrator). Exactly one. An explicit environment branch in the host, no `Host:*` key; the host references only the production adapter it chose (`dotnet new moderato-app --jobs hangfire`). A test on the production adapter replaces it in its fixture: `services.ReplaceModeratoJobsAdapter(jobs => jobs.UseHangfire("Jobs", fallbackName: "Default"))`.

<!-- snippet: adapters-chosen-in-code -->
```csharp
// Banking.Host/Program.cs — The host's own settings: options with a Section constant, validated on start; read here, before the container exists.
builder.Services.AddOptions<WebHostOptions>().BindConfiguration(WebHostOptions.Section).ValidateOnStart();
var host = WebHostOptions.Read(builder.Configuration);

// Adapters are chosen in code: Development, Testing and the build-time OpenAPI run go without cloud services.
var isLocal = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment(
    "Testing") || BuildTimeDocument.IsGenerating;
builder.AddModeratoMessaging(messaging =>
{
    if (isLocal)
        messaging.UseInProcess();
    else
        messaging.UseAzureServiceBus();
});
builder.AddModeratoJobs(jobs =>
{
    if (isLocal)
        jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = host.IsJobsWorkerEnabled);
    else
        jobs.UseHangfire(
            HostSettings.JobsConnectionStringName,
            fallbackName: HostSettings.DefaultConnectionStringName);
});
```

## Tests
`BankingApi.Jobs` (`InMemoryJobs`) + `api.Time` (fake clock): `await api.Jobs.AdvanceAsync(TimeSpan.FromDays(7), api.Time.Advance, ct)` runs due jobs ([example-tests.md](example-tests.md)).
