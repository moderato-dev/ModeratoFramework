using Moderato.Jobs.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Jobs.Contract;

/// <summary>
/// What every adapter guarantees for <see cref="IJobScheduler"/>: running, retries, dead jobs, cancellation,
/// deduplication.
/// </summary>
public abstract class JobSchedulerContract : JobsContract
{
    [Fact]
    public async Task Runs_an_enqueued_job_with_its_arguments()
    {
        await StartAsync();

        await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();

        Assert.Equal("order-42", Assert.Single(Probe.Runs).Key);
    }

    [Fact]
    public async Task Runs_a_scheduled_job_at_its_time_and_not_before()
    {
        await StartAsync();

        await ScheduleAsync("reminder", Host.Now.AddSeconds(10));
        await Host.AdvanceAsync(TimeSpan.FromSeconds(9));
        var runsBefore = Probe.Runs.Count;
        await Host.AdvanceAsync(TimeSpan.FromSeconds(1));

        Assert.Equal(0, runsBefore);
        Assert.Single(Probe.Runs);
    }

    [Fact]
    public async Task Passes_the_job_id_returned_when_scheduling_to_the_job()
    {
        await StartAsync();

        var jobId = await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();

        Assert.Equal(jobId, Assert.Single(Probe.Runs).Context.JobId);
    }

    [Fact]
    public async Task Retries_a_failed_attempt_with_the_same_job_id_after_the_backoff_delay()
    {
        await StartAsync();
        Probe.Script = (run, _) => run.Context.Attempt == 1
            ? throw new InvalidOperationException("Flaky.")
            : Task.CompletedTask;

        var jobId = await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();
        await Host.AdvanceAsync(TimeSpan.FromSeconds(4));
        var attemptsBeforeTheDelay = Probe.Runs.Count;
        await Host.AdvanceAsync(TimeSpan.FromSeconds(1));

        Assert.Equal(1, attemptsBeforeTheDelay);
        Assert.Equal([(jobId, 1), (jobId, 2)], Probe.Runs.Select(r => (r.Context.JobId, r.Context.Attempt)));
    }

    [Fact]
    public async Task Gives_up_after_the_last_attempt_and_keeps_the_job_as_dead()
    {
        await StartAsync();
        Failing("order-42");

        var jobId = await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();
        await Host.AdvanceAsync(TimeSpan.FromMinutes(1));
        await Host.AdvanceAsync(TimeSpan.FromMinutes(1));

        Assert.Equal([1, 2, 3], Probe.Runs.Select(r => r.Context.Attempt));
        Assert.True(await Host.IsDeadAsync(jobId));
    }

    [Fact]
    public async Task Keeps_a_permanently_failed_job_as_dead_without_retrying()
    {
        await StartAsync();
        Rejecting("order-42");

        var jobId = await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();
        await Host.AdvanceAsync(TimeSpan.FromMinutes(1));

        Assert.Single(Probe.Runs);
        Assert.True(await Host.IsDeadAsync(jobId));
    }

    [Fact]
    public async Task Runs_a_job_again_when_it_is_scheduled_again_so_jobs_must_be_idempotent()
    {
        await StartAsync();

        await EnqueueAsync("order-42");
        await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();

        Assert.Equal(2, Probe.Runs.Count);
        Assert.Equal(["order-42"], Probe.Effects);
    }

    [Fact]
    public async Task Cancels_a_pending_job_so_it_never_runs()
    {
        await StartAsync();

        var jobId = await ScheduleAsync("reminder", Host.Now.AddSeconds(10));
        var isCancelled = await FromScopeAsync(scheduler => scheduler.CancelAsync(jobId, Cancel));
        await Host.AdvanceAsync(TimeSpan.FromSeconds(20));

        Assert.True(isCancelled);
        Assert.Empty(Probe.Runs);
    }

    [Fact]
    public async Task Does_not_cancel_a_finished_job()
    {
        await StartAsync();
        var jobId = await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();

        var isCancelled = await FromScopeAsync(scheduler => scheduler.CancelAsync(jobId, Cancel));

        Assert.False(isCancelled);
    }

    [Fact]
    public async Task Does_not_cancel_an_unknown_job()
    {
        await StartAsync();

        var isCancelled = await FromScopeAsync(scheduler => scheduler.CancelAsync("no-such-job", Cancel));

        Assert.False(isCancelled);
    }

    [Fact]
    public async Task Adds_no_second_job_while_one_with_the_same_deduplication_key_is_pending()
    {
        await StartAsync();

        var first = await ScheduleAsync("reminder", Host.Now.AddSeconds(10), JobOptions.Deduplicate("hold-7"));
        var second = await ScheduleAsync("reminder", Host.Now.AddSeconds(5), JobOptions.Deduplicate("hold-7"));
        await Host.AdvanceAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(first, second);
        Assert.Single(Probe.Runs);
    }

    [Fact]
    public async Task Adds_no_second_job_while_the_one_with_the_same_deduplication_key_waits_for_a_retry()
    {
        await StartAsync();
        Probe.Script = (run, _) => run.Context.Attempt == 1
            ? throw new InvalidOperationException("Flaky.")
            : Task.CompletedTask;

        var first = await EnqueueAsync("order-42", JobOptions.Deduplicate("order-42"));
        await Host.RunDueJobsAsync();
        var second = await EnqueueAsync("order-42", JobOptions.Deduplicate("order-42"));

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Accepts_a_deduplication_key_again_once_its_job_has_succeeded()
    {
        await StartAsync();

        await EnqueueAsync("order-42", JobOptions.Deduplicate("order-42"));
        await Host.RunDueJobsAsync();
        await EnqueueAsync("order-42", JobOptions.Deduplicate("order-42"));
        await Host.RunDueJobsAsync();

        Assert.Equal(2, Probe.Runs.Count);
    }

    [Fact]
    public async Task Accepts_a_deduplication_key_again_once_its_job_is_dead()
    {
        await StartAsync();
        Rejecting("order-42");

        var first = await EnqueueAsync("order-42", JobOptions.Deduplicate("order-42"));
        await Host.RunDueJobsAsync();
        var second = await EnqueueAsync("order-42", JobOptions.Deduplicate("order-42"));

        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task Accepts_a_deduplication_key_again_once_its_job_was_cancelled()
    {
        await StartAsync();

        var first = await ScheduleAsync("reminder", Host.Now.AddSeconds(10), JobOptions.Deduplicate("hold-7"));
        Assert.True(await FromScopeAsync(scheduler => scheduler.CancelAsync(first, Cancel)));
        var second = await ScheduleAsync("reminder", Host.Now.AddSeconds(10), JobOptions.Deduplicate("hold-7"));

        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task Keeps_the_deduplication_keys_of_tenants_apart()
    {
        await StartAsync();

        var acme = await EnqueueAsync("order-42", JobOptions.Deduplicate("order-42"), tenant: TestTenants.Acme);
        var globex = await EnqueueAsync("order-42", JobOptions.Deduplicate("order-42"), tenant: TestTenants.Globex);
        await Host.RunDueJobsAsync();

        Assert.NotEqual(acme, globex);
        Assert.Equal(2, Probe.Runs.Count);
    }

    [Fact]
    public async Task Keeps_the_jobs_of_a_suspended_tenant_and_runs_them_after_the_suspension_is_lifted()
    {
        await StartAsync();
        Tenants.SetStatus(TestTenants.Acme, TenantStatus.Suspended);
        await EnqueueAsync("acme", JobOptions.Deduplicate("mail"), tenant: TestTenants.Acme);
        await EnqueueAsync("globex", tenant: TestTenants.Globex);

        await Host.AdvanceAsync(TimeSpan.FromMinutes(3));
        Assert.Equal(["globex"], Probe.Runs.Select(run => run.Key));

        Tenants.SetStatus(TestTenants.Acme, TenantStatus.Active);
        await Host.AdvanceAsync(TimeSpan.FromMinutes(1));

        Assert.Equal(["globex", "acme"], Probe.Runs.Select(run => run.Key));
        Assert.Equal(1, Probe.Runs[1].Context.Attempt);
    }
}
