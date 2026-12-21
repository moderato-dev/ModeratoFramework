using System.Diagnostics;
using Hangfire.States;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.Abstractions;
using Moderato.Jobs.Contract;
using Moderato.Jobs.Hangfire.Tests.Fixtures;

namespace Moderato.Jobs.Hangfire.Tests;

/// <summary>
/// What the Hangfire adapter adds to the contract: Hangfire's own clock and states, shutdown, shared storage.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RunningJobsOnHangfire(
    HangfireDatabase database
) : JobsContract,
    IClassFixture<HangfireDatabase>
{
    private Action<IServiceCollection> _configureServices = _ => { };
    private Action<HangfireJobsOptions>? _options;
    private TimeProvider? _clock;
    private bool _isRestart;

    private HangfireContractHost Hangfire => (HangfireContractHost)Host;

    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Moderato",
        "MOD0302",
        Justification = "Proves Hangfire's own delayed-job scheduler, which decides 'due' on SQL Server's real clock.")]
    public async Task Runs_a_scheduled_job_through_Hangfires_own_delayed_scheduler_on_the_system_clock()
    {
        _clock = TimeProvider.System;
        _options = o => o.SchedulePollingInterval = TimeSpan.FromMilliseconds(200);
        await StartAsync();

        var jobId = await ScheduleAsync("reminder", Host.Now.AddSeconds(1));
        await WaitUntilAsync(() => Probe.Runs.Count == 1);

        var run = Assert.Single(Probe.Runs);
        Assert.Equal(jobId, run.Context.JobId);
        Assert.True(TimeProvider.System.GetUtcNow() >= run.Context.ScheduledFor);
    }

    [Fact]
    public async Task Keeps_a_dead_job_in_Hangfires_failed_state_with_its_error()
    {
        await StartAsync();
        Rejecting("order-42");

        var jobId = await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();

        using var connection = Hangfire.Storage.Storage.GetConnection();
        var state = connection.GetStateData(jobId);
        Assert.Equal(FailedState.StateName, state.Name);
        Assert.StartsWith("contract.order-gone: ", state.Data["ExceptionMessage"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Waits_for_a_retry_in_Hangfires_scheduled_state_as_the_same_background_job()
    {
        await StartAsync();
        Failing("order-42");

        var jobId = await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();

        using var connection = Hangfire.Storage.Storage.GetConnection();
        Assert.Equal(ScheduledState.StateName, connection.GetStateData(jobId).Name);
        Assert.Equal("2", connection.GetJobParameter(jobId, "Moderato.Attempt"));
    }

    [Fact]
    public async Task Does_not_cancel_a_running_job()
    {
        var started = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        await StartAsync();
        Probe.Script = async (_, _) =>
        {
            started.SetResult();
            await release.Task;
        };

        var jobId = await EnqueueAsync("order-42");
        var running = Host.RunDueJobsAsync();
        await started.Task.WaitAsync(Cancel);
        var isCancelled = await FromScopeAsync(scheduler => scheduler.CancelAsync(jobId, Cancel));
        release.SetResult();
        await running;

        Assert.False(isCancelled);
        Assert.Single(Probe.Runs);
    }

    [Fact]
    public async Task Interrupts_a_running_attempt_at_shutdown_and_runs_it_again_after_restart_with_the_same_attempt()
    {
        var started = new TaskCompletionSource();
        await StartAsync();
        Probe.Script = async (_, cancellationToken) =>
        {
            if (Probe.Runs.Count == 1)
            {
                started.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
        };

        var jobId = await EnqueueAsync("order-42");
        _ = Host.RunDueJobsAsync();
        await started.Task.WaitAsync(Cancel);
        await Hangfire.StopHostedServicesAsync();
        await Hangfire.StartHostedServicesAsync();
        await WaitUntilAsync(() => Probe.Runs.Count == 2);

        Assert.Equal([(jobId, 1), (jobId, 1)], Probe.Runs.Select(r => (r.Context.JobId, r.Context.Attempt)));
        Assert.False(await Host.IsDeadAsync(jobId));
    }

    [Fact]
    public async Task Adds_one_job_for_a_deduplication_key_when_two_servers_share_the_storage()
    {
        await StartAsync();
        await using var other = await StartOtherHostAsync();
        var runAt = Host.Now.AddHours(1);

        var ids = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => ScheduleFromAsync(i % 2 == 0
            ? Hangfire
            : other, runAt, "hold-7")));

        Assert.Single(ids.Distinct());
    }

    [Fact]
    public async Task Keeps_recurring_jobs_in_storage_so_the_next_start_removes_those_no_longer_declared()
    {
        await StartAsync(
            jobs => jobs.AddRecurring(
                "contract.host-tick",
                new HostTickArgs(),
                JobSchedule.Cron("0 3 * * *"),
                "Europe/Brussels",
                RecurringScope.Host));
        var declared = await Host.Services.GetRequiredService<IRecurringJobBackend>().GetIdsAsync(Cancel);

        await Host.DisposeAsync();
        _isRestart = true;
        await StartAsync();
        var afterRestart = await Host.Services.GetRequiredService<IRecurringJobBackend>().GetIdsAsync(Cancel);

        Assert.Equal(["contract.host-tick"], declared);
        Assert.Empty(afterRestart);
    }

    [Fact]
    public async Task Triggers_recurring_occurrences_from_its_own_poller_on_the_registered_clock()
    {
        _options = o => o.SchedulePollingInterval = TimeSpan.FromSeconds(30);
        await StartAsync(
            jobs => jobs.AddRecurring(
                "contract.host-tick",
                new HostTickArgs(),
                JobSchedule.Every(TimeSpan.FromMinutes(1)),
                "Etc/UTC",
                RecurringScope.Host));

        Hangfire.Time.Advance(TimeSpan.FromSeconds(30));
        await WaitUntilAsync(() => Probe.RunsOf("contract.host-tick").Count == 1);

        Assert.Equal(0, Assert.Single(Probe.RunsOf("contract.host-tick")).Context.ScheduledFor.Second);
    }

    [Fact]
    public async Task Only_stores_jobs_when_the_server_is_disabled()
    {
        _options = o => o.IsServerEnabled = false;
        await StartAsync();

        var jobId = await EnqueueAsync("order-42");

        using var connection = Hangfire.Storage.Storage.GetConnection();
        Assert.Equal(EnqueuedState.StateName, connection.GetStateData(jobId).Name);
        Assert.Empty(Hangfire.Storage.Storage.GetMonitoringApi().Servers());
    }

    [Fact]
    public async Task Stopping_the_server_twice_at_once_and_again_after_it_was_disposed_is_clean()
    {
        await StartAsync();
        var server = Hangfire.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>()
            .OfType<HangfireJobsServer>().Single();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        await Task.WhenAll(server.StopAsync(timeout.Token), server.StopAsync(timeout.Token));
        server.Dispose();
        await server.StopAsync(new CancellationToken(canceled: true));

        Assert.Empty(Hangfire.Storage.Storage.GetMonitoringApi().Servers());
    }

    protected override async Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices)
    {
        _configureServices = configureServices;
        if (!_isRestart)
        {
            await database.ResetAsync();
        }

        return await HangfireContractHost.StartAsync(database.ConnectionString, configureServices, _options, _clock);
    }

    /// <summary>Another host on the same storage: a second server, or this one after a restart.</summary>
    private Task<HangfireContractHost> StartOtherHostAsync() =>
        HangfireContractHost.StartAsync(database.ConnectionString, _configureServices, _options, _clock);

    private static async Task<string> ScheduleFromAsync(HangfireContractHost host, DateTimeOffset runAt, string key)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IJobScheduler>()
            .ScheduleAsync(new ProbeArgs(key), runAt, JobOptions.Deduplicate(key), Cancel);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var waited = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(waited.Elapsed < TimeSpan.FromSeconds(30), "The condition did not hold within 30 seconds.");
            await Task.Delay(TimeSpan.FromMilliseconds(20), Cancel);
        }
    }
}
