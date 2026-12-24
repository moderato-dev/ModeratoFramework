using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.Abstractions;
using Moderato.Jobs.Contract;

namespace Moderato.Jobs.InMemory.Tests;

/// <summary>The test API of the in-memory adapter, used by application flow tests.</summary>
public sealed class TheInMemoryAdapter : JobsContract
{
    private InMemoryContractHost InMemory => (InMemoryContractHost)Host;

    private InMemoryJobs Jobs => InMemory.Jobs;

    protected override async Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices) =>
        await InMemoryContractHost.StartAsync(configureServices);

    [Fact]
    public async Task Lists_pending_jobs_with_their_due_time_attempt_and_arguments()
    {
        await StartAsync();

        var jobId = await ScheduleAsync("reminder", Host.Now.AddMinutes(5), JobOptions.Deduplicate("hold-7"));

        var job = Assert.Single(Jobs.Scheduled);
        Assert.Equal(
            (jobId, "contract.probe", Host.Now.AddMinutes(5), 1, "-/contract.probe/hold-7", false),
            (job.Id, job.Name, job.DueAt, job.Attempt, job.DeduplicationKey, job.IsRunning));
        Assert.Equal("""{"key":"reminder"}""", job.Envelope.ArgsJson);
    }

    [Fact]
    public async Task Lists_a_job_waiting_for_a_retry_with_its_next_attempt_and_last_error()
    {
        await StartAsync();
        Failing("order-42");

        await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();

        var job = Assert.Single(Jobs.Scheduled);
        Assert.Equal((2, Host.Now.AddSeconds(5)), (job.Attempt, job.DueAt));
        Assert.Equal("System.InvalidOperationException: Scripted failure.", job.LastError);
    }

    [Fact]
    public async Task Lists_dead_jobs_with_their_error_and_attempts()
    {
        await StartAsync();
        Rejecting("order-42");

        var jobId = await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();

        var dead = Assert.Single(Jobs.Dead);
        Assert.Equal((jobId, "contract.probe", 1), (dead.Id, dead.Name, dead.Attempts));
        Assert.StartsWith("contract.order-gone: ", dead.Error, StringComparison.Ordinal);
        Assert.Empty(Jobs.Scheduled);
    }

    [Fact]
    public async Task Lists_the_recurring_jobs_applied_at_start()
    {
        await StartAsync(
            jobs => jobs.AddRecurring(
                "contract.host-tick",
                new HostTickArgs(),
                JobSchedule.Cron("0 3 * * *"),
                "Europe/Brussels",
                RecurringScope.Host));

        var recurring = Assert.Single(Jobs.Recurring);
        Assert.Equal(
            ("contract.host-tick", "0 3 * * *", "Europe/Brussels"),
            (recurring.Id, recurring.Cron, recurring.TimeZoneId));
    }

    [Fact]
    public async Task Reports_when_the_next_job_is_due()
    {
        await StartAsync();
        var nothingDue = Jobs.NextDueAt;

        await ScheduleAsync("reminder", Host.Now.AddMinutes(5));

        Assert.Null(nothingDue);
        Assert.Equal(Host.Now.AddMinutes(5), Jobs.NextDueAt);
    }

    [Fact]
    public async Task Returns_the_number_of_attempts_it_ran()
    {
        await StartAsync();
        await EnqueueAsync("order-42");
        await EnqueueAsync("order-43");

        var attempts = await Jobs.RunDueAsync(Cancel);

        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task Keeps_a_job_interrupted_by_shutdown_for_the_next_run_with_the_same_attempt()
    {
        await StartAsync();
        using var shutdown = new CancellationTokenSource();
        Probe.Script = async (run, token) =>
        {
            if (Probe.Runs.Count == 1)
            {
                await shutdown.CancelAsync();
                token.ThrowIfCancellationRequested();
            }
        };
        await EnqueueAsync("order-42");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Jobs.RunDueAsync(shutdown.Token));
        var interrupted = Assert.Single(Jobs.Scheduled);
        await Host.RunDueJobsAsync();

        Assert.Equal((1, false), (interrupted.Attempt, interrupted.IsRunning));
        Assert.Equal([1, 1], Probe.Runs.Select(r => r.Context.Attempt));
        Assert.Empty(Jobs.Scheduled);
    }

    [Fact]
    public async Task Keeps_the_next_occurrence_when_an_unchanged_recurring_job_is_applied_again()
    {
        await StartAsync(
            jobs => jobs.AddRecurring(
                "contract.host-tick",
                new HostTickArgs(),
                JobSchedule.Cron("0 3 * * *"),
                "Etc/UTC",
                RecurringScope.Host));
        var nextBefore = Jobs.NextDueAt;
        await Host.SimulateDowntimeAsync(TimeSpan.FromHours(1));

        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IRecurringJobs>()
            .AddOrUpdateAsync(
                "contract.host-tick",
                new HostTickArgs(),
                JobSchedule.Cron("0 3 * * *"),
                "Etc/UTC",
                RecurringScope.Host,
                Cancel);

        Assert.Equal(nextBefore, Jobs.NextDueAt);
    }

    [Fact]
    public async Task Runs_retries_at_their_time_while_advancing()
    {
        await StartAsync();
        var ranAt = new List<DateTimeOffset>();
        Probe.Script = (_, _) =>
        {
            ranAt.Add(Host.Now);
            throw new InvalidOperationException("Mail server down.");
        };

        await EnqueueAsync("order-42");
        await Jobs.AdvanceAsync(TimeSpan.FromMinutes(1), InMemory.Time.Advance, Cancel);

        var start = InMemoryContractHost.Start;
        Assert.Equal([start, start.AddSeconds(5), start.AddSeconds(15)], ranAt);
        Assert.Equal(start.AddMinutes(1), Host.Now);
        Assert.Single(Jobs.Dead);
    }
}
