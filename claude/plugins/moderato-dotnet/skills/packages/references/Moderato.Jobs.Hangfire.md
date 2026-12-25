# Moderato.Jobs.Hangfire

The production job adapter: Hangfire core 1.8 on SQL Server (schema `hangfire`) behind the `Moderato.Jobs` ports. Retries, deduplication and recurring schedules follow the runtime, not Hangfire's defaults. No Hangfire Pro.

## Install
1. `<PackageReference Include="Moderato.Jobs.Hangfire" />` in the host.
2. `builder.AddModeratoJobs(j => j.UseHangfire("Jobs", fallbackName: "Default"))`: `ConnectionStrings:Jobs`, else `Default`, as the Migrator ([Connection strings](Moderato.Migrations.md#connection-strings)).
3. Before the app starts: `.AddHangfire()` in the app's Migrator (generated when it references this package, [Moderato.Modularity.Generators](Moderato.Modularity.Generators.md)), which runs `HangfireJobsSchema.InstallAsync(connectionString, "hangfire", ct)` (DDL rights); or run `HangfireJobsSchema.GetInstallScript("hangfire")`.
4. Optional dashboard: `app.MapModeratoJobsDashboard("ops.jobs")` (authorization policy required).

## Use
```csharp
builder.Services.AddAuthorization();
builder.Services.AddModeratoJobs(j => j.UseHangfire("Jobs", o => o.IsServerEnabled = false, fallbackName: "Default"));   // web-only host: stores, never runs
app.MapModeratoJobsDashboard("ops.jobs");                // GET /hangfire, only for policy "ops.jobs"
app.MapModeratoJobsDashboard("ops.jobs", "/ops/jobs");   // other path

// Tests (slow): shared contract host on SQL Server, virtual clock
await using var host = await HangfireContractHost.StartAsync(database, services => { });
```

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`SchemaName`|`hangfire`|SQL schema of Hangfire's tables; not blank|
|`IsSchemaInstalledAtStart`|`false`|`true`: the host installs/migrates the schema at start (needs DDL rights; local runs). `false`: start fails unless schema version ≥ `HangfireJobsSchema.RequiredVersion` (9)|
|`Queue`|`default`|Queue new jobs go to; `[a-z0-9_-]+`|
|`ServerQueues`|`[Queue]`|Queues this host's workers take, in priority order; not empty|
|`IsServerEnabled`|`true`|`false`: no workers, no recurring poller (enqueue-only host)|
|`WorkerCount`|Hangfire's (`min(5 × CPUs, 20)`)|Workers; ≥ 1|
|`SchedulePollingInterval`|15 s|Hangfire's delayed-job poll and the recurring poll (on the registered `TimeProvider`); > 0|
|`QueuePollInterval`|`Zero` (= 200 ms)|Queue fetch poll; ≥ 0|
|`StopTimeout`|`Zero`|Grace for running attempts before their token is cancelled at shutdown; ≥ 0|

## Behaviour
|Case|Result|
|-|-|
|Job ID|Hangfire background job ID; stays the same through retries|
|Dashboard|Job shown by its Moderato name; arguments are strings (name, args JSON, context JSON, scheduled for)|
|`Retry(delay)`|Same background job back to `Scheduled` at now + delay (rounded up to a whole second), attempt + 1 (job parameter `Moderato.Attempt`); Hangfire's automatic retry is off|
|`Dead(error)`|`Failed` state with the error as exception message; deduplication key freed|
|`IDeadJobs`|The jobs in `Failed` state; replay and discard change the state under a distributed lock per job, expecting `Failed` (attempt parameter reset to 1 on replay)|
|`Interrupted` (shutdown)|Hangfire requeues the job; runs again with the same attempt|
|`Postponed(delay)`|Back to `Scheduled` at now + delay, same attempt|
|Host stops|Server stops after `StopTimeout`; stopping again, concurrently or after dispose is a no-op|
|Deduplication key|Hash `moderato:dedup:<sha256>` under a distributed lock of the same name: one job per key across servers; freed on `Succeeded`/`Failed`/`Deleted`; stale entries replaced|
|`CancelAsync`|`Deleted` if `Enqueued`/`Scheduled`/`Awaiting`; `false` when running, finished or unknown|
|Recurring|Not Hangfire's recurring jobs (page stays empty): definitions in hash `moderato:recurring:<id>`, due set `moderato:recurring`; evaluated by the runtime (`GetNextOccurrence`) under lock `moderato:recurring:lock`|
|Recurring after downtime|One occurrence (the first missed); next one computed from now|
|Same declaration applied again|Next occurrence kept; a changed cron or zone recomputes it|
|Recurring ID longer than 81 characters|`ArgumentException` (Hangfire key column is 100)|
|Missing connection string|`InvalidOperationException` naming `ConnectionStrings:<name>` and the fallback; a blank value does not fall back|
|Hangfire logs|Forwarded to the running host's `ILoggerFactory`|
|Hangfire globals (`JobStorage.Current`, global filters)|Not used; filters per host (no `AutomaticRetry`, no `CaptureCulture`)|

## Why not Hangfire's recurring jobs
Cronos (inside Hangfire.Core) runs a step or range in the minute or hour field in both passes of the autumn overlap, also with a fixed hour (`*/30 2 * * *`, `Every(2 hours)`); the runtime runs those once. Misfire handling `Relaxed` passes the poll time, not the occurrence. Both are pinned by `ComparingHangfiresCronWithTheRuntime`.

## Schema
- Default: the pipeline installs; the app needs only data rights on the schema (`SELECT`, `INSERT`, `UPDATE`, `DELETE`).
- Upgrading Hangfire to a new schema version: rerun `InstallAsync` (migrations included) before deploying the app.

## Contract tests
- `HangfireContractHost : IJobsContractHost` (test project): real Hangfire server on SQL Server (`TestSqlServer`, `[Trait("Category", "slow")]`), `FakeTimeProvider` one year ahead so Hangfire's own scheduler never fires; the host enqueues due scheduled jobs and triggers occurrences on the virtual clock, then waits until those jobs have left the queue, also one its own server already started; not for jobs an unfinished call waits for or another server runs.
- `RunningJobsOnHangfire` proves the rest on the real clock and storage (delayed scheduler, shutdown requeue, two servers, failed state).

## Rules
- [Architecture: outbox and jobs](../../dotnet-backend/references/architecture.md)
- [Moderato.Jobs](Moderato.Jobs.md)
- ADR-0020 (jobs behind ports), ADR-0006 (no Hangfire Pro)
