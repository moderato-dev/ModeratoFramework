# Moderato.Jobs.InMemory

A complete job adapter in memory, driven by `TimeProvider`: for flow tests without infrastructure and for local runs. **Not durable: pending, dead and recurring jobs are lost when the process stops.** Never in production.

## Install
1. `<PackageReference Include="Moderato.Jobs.InMemory" />` in the host (or test project).
2. `builder.AddModeratoJobs(j => j.UseInMemory())`; tests: `j.UseInMemory(o => o.IsWorkerEnabled = false)` and drive it.

## Use
```csharp
// Flow test: fake time, no worker; InMemoryJobs is a singleton
services.AddSingleton<TimeProvider>(time);   // FakeTimeProvider
services.AddModeratoJobs(j => j.UseInMemory(o => o.IsWorkerEnabled = false));
var jobs = provider.GetRequiredService<InMemoryJobs>();

await scheduler.ScheduleAsync(new ProbeArgs("reminder"), time.GetUtcNow().AddMinutes(5), JobOptions.Deduplicate("hold-7"), ct);
var job = Assert.Single(jobs.Scheduled);           // Id, Name, DueAt, Attempt, DeduplicationKey, IsRunning, Envelope.ArgsJson

await jobs.RunDueAsync(ct);                        // runs what is due now (and what that makes due now)
await jobs.AdvanceAsync(TimeSpan.FromMinutes(10), time.Advance, ct);   // steps the clock through retries and occurrences
Assert.Empty(jobs.Dead);                           // Id, Name, Attempts, Error, DiedAt
```

|Member|Meaning|
|-|-|
|`Scheduled`|Pending jobs (scheduled, running, waiting for a retry), in due order: `ScheduledJob`|
|`Dead`|Jobs that never run again: `DeadJob`|
|`IDeadJobs`|`InMemoryJobs` is also the `IDeadJobs`: replay queues the job again with its stored context|
|`Recurring`|Stored `RecurringJobDefinition`s|
|`NextDueAt`|Earliest due job (not running) or occurrence; `null` = nothing|
|`RunDueAsync(ct)`|Occurrences, then due jobs side by side, repeated until nothing is due; returns the attempts run|
|`AdvanceAsync(duration, advanceClock, ct)`|Moves the clock to each due time in turn and runs it, then to the end|

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`IsWorkerEnabled`|`true`|Hosted worker that calls `RunDueAsync` every poll (local runs)|
|`PollInterval`|1 s|Worker poll on the registered `TimeProvider`; > 0|

## Behaviour
|Case|Result|
|-|-|
|Process restart|Everything lost; at start there are no stored recurring IDs, so nothing to remove|
|Job IDs|`job-1`, `job-2`, … per instance|
|Two calls of `RunDueAsync` at once|A job runs in one of them; each waits only for the jobs it started|
|Recurring after a clock jump (downtime)|One occurrence (the first missed); next one computed from now|
|Same declaration applied again|Next occurrence kept; a changed cron or zone recomputes it|
|Shutdown token cancelled|Running attempts interrupted; they stay pending with the same attempt|
|Suspended tenant|Its job stays pending, due again after a minute, same attempt|
|Worker run fails (tenant catalog down)|Logged; next poll tries again|

## Contract tests
- Shared source `tests/Shared/JobsContract` (namespace `Moderato.Jobs.Contract`): `JobSchedulerContract`, `JobContextContract`, `RecurringJobsContract`, base `JobsContract`.
- An adapter links them (`<Compile Include="../Shared/JobsContract/**/*.cs" LinkBase="Contract" />`, `<Using Include="Xunit" />`, references Moderato.MultiTenancy and Moderato.Auditing), implements `IJobsContractHost` (`RunDueJobsAsync`, `AdvanceAsync`, `SimulateDowntimeAsync`, `IsDeadAsync`) and one sealed class per contract overriding `StartHostAsync`. This package is the first implementation (`InMemoryContractHost`).

## Rules
- [Testing](../../dotnet-testing/SKILL.md)
- [Architecture: outbox and jobs](../../dotnet-backend/references/architecture.md)
- ADR-0020 (jobs behind ports), ADR-0017 (jobs need no local dependency)
