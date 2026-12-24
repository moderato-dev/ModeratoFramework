# Moderato.Jobs

The adapter-agnostic job runtime: explicit registration per module, `IJobScheduler`, the executor (new scope, context, trace, retries, metrics) and the recurring declarations. Adapters plug in through string-only ports.

## Install
1. `<PackageReference Include="Moderato.Jobs" />` in the module project and the host, plus one adapter package in the host.
2. Module, in `Install`: `services.AddJobs(Name, j => …)`. Host: `builder.AddModeratoJobs(j => j.UseInMemory())` (or `UseHangfire(…)`); exactly one adapter.
3. Multi-tenancy (`PerTenant`, tenant restore): `AddModeratoMultiTenancy`; audit scope: `AddModeratoAuditing`. Strongly typed values in arguments need no registration (generated `[JsonConverter]`); arguments respect required constructor parameters and nullable annotations (read: the job fails; write: a `null` in a non-nullable member throws on enqueue).
4. OpenTelemetry: `tracing.AddSource(JobsTelemetry.ActivitySourceName)`, `metrics.AddMeter(JobsTelemetry.MeterName)`.

## Use
```csharp
// ReservationsModule.Install
services.AddJobs(Name, j => j
    .AddJob<ExpireHoldJob>()                                             // name: ExpireHoldJob.Name; args: its IJob<ExpireHoldArgs>
    .AddJob<RecalculatePriceLevelsJob>(JobRetryPolicy.Default with { MaxAttempts = 3 })
    .AddRecurring(RecalculatePriceLevelsJob.Name, new RecalculatePriceLevelsArgs(),
        JobSchedule.Cron("*/5 * * * *"), "Europe/Brussels", RecurringScope.PerTenant));

// Host
builder.AddModeratoJobs(j => j.UseInMemory());
builder.AddModeratoJobs(j =>
{
    j.DefaultRetryPolicy = JobRetryPolicy.Default with { InitialDelay = TimeSpan.FromSeconds(5) };
    j.ConfigureJson(o => o.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);   // or a source-generated context
    j.UseInMemory();
});
```

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`DefaultRetryPolicy`|`JobRetryPolicy.Default`|Jobs registered without a policy|
|`RandomSource`|`Random.Shared.NextDouble`|Jitter source, 0 ≤ x < 1; tests: `() => 0.5` (no jitter)|
|`ConfigureJson(…)`|Web defaults + ID converters|Arguments JSON|
|`TimeProvider`|`TimeProvider.System`|Registered one wins|

## Behaviour
|Case|Result|
|-|-|
|Job name (`static Name` of the job) / recurring ID not `<module>.<kebab-name>` of its module|`ArgumentException`|
|Module's jobs added twice; name, args type or recurring ID twice|`InvalidOperationException`|
|`AddRecurring` for args without a job in the module; Windows or unknown time zone|`InvalidOperationException` / `ArgumentException`|
|No adapter, two adapters, `AddModeratoJobs` twice|`InvalidOperationException`|
|`services.ReplaceModeratoJobsAdapter(j => j.UseHangfire("Jobs", fallbackName: "Default"))` after the host registered its services (test fixture, `ConfigureTestServices`)|The host's adapter and its services removed, the new one registered; jobs, retry policy, JSON options stay. Without `AddModeratoJobs`: `InvalidOperationException`|
|Host start|Declarations added or updated; stored recurring IDs of this host's job modules that are no longer declared removed; other modules' IDs kept|
|`PerTenant` declared without `ITenantCatalog`|`InvalidOperationException` at start|
|Attempt throws, or returns `JobOutcome.Retry(error)` (`From` of a `ConcurrencyError`)|`Retry(delay)` until `MaxAttempts`, then `Dead(error)`; a returned error is `"<code>: <error>"`|
|Returns `JobOutcome.Reject(error)` (`From` of any other kind, `StaleVersionError`), unknown job name, unreadable args or context|`Dead` at once|
|Returns `default(JobOutcome)`|A bug: retried like an exception|
|Shutdown token cancelled during the attempt|`Interrupted`: runs again, same attempt|
|A context gate is closed (suspended tenant), or its check fails|`Postponed(delay)`: runs again after a minute, same attempt|
|Other `OperationCanceledException` (HTTP timeout)|Retried|
|Recurring occurrence|Enqueues the job once (host) or per tenant (catalog read each time), key `<tenant or ->/recurring/<id>`: no overlap; one tenant's enqueue failure is logged, the others continue|
|Occurrence of a job no longer registered|Warning, nothing enqueued|
|Deduplication key passed to the adapter|`<tenant or ->/<job name>/<key>`|

## Telemetry
|Name|What|
|-|-|
|Activity `job.execute` (`Moderato.Jobs`, Consumer)|One attempt; child of the trace captured at schedule time, also when `Moderato.Context` is not sampled. Tags `job.name`, `job.id`, `job.attempt`, `job.outcome`; error status and exception on failure|
|Activity `job.trigger`|One recurring occurrence; tag `job.recurring_id`|
|`moderato.jobs.executed` · `failed` · `retried` · `dead`|Counters, tag `job.name`|
|`moderato.jobs.duration`|Histogram (s), tags `job.name`, `job.outcome`|
|Logs|Succeeded (Information), retrying (Warning), dead/unreadable/occurrence failed (Error); IDs and names only|

## Writing an adapter
|Port|Contract|
|-|-|
|`IJobBackend.EnqueueAsync(envelope, runAt?, key?)`|Store; same key pending → return that ID; job ID stable over attempts|
|`IJobBackend.CancelAsync(jobId)`|Remove a pending, not running job → `true`; else `false`|
|`IRecurringJobs`|Runtime port (namespace `Moderato.Jobs`): `AddOrUpdateAsync(id, args, schedule, ianaZone, scope)`, `RemoveAsync(id)`; the runtime applies declarations through it at host start; app code never calls it. Scoped: a schedule added in the scope of a user keeps that user (`RecurringJobDefinition.TriggeredByUserId`)|
|`IRecurringJobBackend`|`AddOrUpdateAsync` (unchanged schedule keeps its next occurrence), `RemoveAsync`, `GetIdsAsync`|
|`JobProcessing`|Registered by the adapter: `IsEnabled` = this host runs the jobs (in-memory `IsWorkerEnabled`, Hangfire `IsServerEnabled`); `IsCrossProcess`: the store is shared between hosts (Hangfire: yes; in-memory: no)|
|Run a job|`await executor.ExecuteAsync(envelope, jobId, attempt, shutdownToken)` (runs it as `system:job:<name>`), then carry out the `JobAttemptOutcome` (`Succeeded`, `Retry(delay, error)`, `Dead(error)`, `Postponed(delay)`, `Interrupted`); native retry off|
|Run an occurrence|`executor.TriggerRecurringAsync(definition, occurrence)` once per due occurrence; after downtime once|
|Register|`public static ModeratoJobsBuilder UseX(this ModeratoJobsBuilder j)` → `j.UseAdapter("X", services => …)`|
|Prove|Link `tests/Shared/JobsContract` and implement `IJobsContractHost` ([in-memory](Moderato.Jobs.InMemory.md))|

## Rules
- [Architecture: outbox and jobs](../../dotnet-backend/references/architecture.md)
- [Multitenancy: jobs](../../dotnet-backend/references/multitenancy.md)
- [Observability](../../../../moderato-engineering/skills/observability/SKILL.md)
- ADR-0020 (jobs behind ports), ADR-0001 (explicit wiring)
