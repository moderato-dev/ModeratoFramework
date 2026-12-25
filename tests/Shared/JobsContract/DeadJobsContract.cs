using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs.Contract;

/// <summary>What every adapter's <see cref="IDeadJobs"/> guarantees: list without content, replay in the tenant of the
/// job, handled once.</summary>
public abstract class DeadJobsContract : JobsContract
{
    private IDeadJobs DeadJobs => Host.Services.GetRequiredService<IDeadJobs>();

    [Fact]
    public async Task Lists_type_time_error_attempts_source_and_tenant_of_dead_jobs()
    {
        await StartAsync();
        Rejecting("order-42");
        var jobId = await EnqueueAsync("order-42", tenant: TestTenants.Acme);
        await Host.RunDueJobsAsync();

        var entry = Assert.Single(await DeadJobs.ListAsync(10, Cancel));

        Assert.Equal(jobId, entry.Id);
        Assert.Equal(
            ("contract.probe", "contract", TestTenants.Acme, 1),
            (entry.Type, entry.Source, entry.TenantId, entry.Attempts));
        Assert.NotEmpty(entry.Error);
        Assert.True(entry.At > DateTimeOffset.UnixEpoch);
    }

    [Fact]
    public async Task Gives_the_arguments_in_a_separate_call()
    {
        await StartAsync();
        Rejecting("order-42");
        var jobId = await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();

        var content = await DeadJobs.GetContentAsync(jobId, Cancel);

        Assert.Contains("order-42", content?.Body, StringComparison.Ordinal);
        Assert.Null(await DeadJobs.GetContentAsync("unknown-job", Cancel));
    }

    [Fact]
    public async Task Replays_a_dead_job_in_the_tenant_of_the_job()
    {
        await StartAsync();
        Rejecting("order-42");
        var jobId = await EnqueueAsync("order-42", tenant: TestTenants.Acme);
        await Host.RunDueJobsAsync();
        Probe.Outcome = _ => JobOutcome.Succeeded;

        Assert.True(await DeadJobs.ReplayAsync(jobId, Cancel));
        await Host.RunDueJobsAsync();

        Assert.Empty(await DeadJobs.ListAsync(10, Cancel));
        Assert.Equal(2, Probe.Runs.Count);
        Assert.Equal(Probe.Runs[0].TenantId, Probe.Runs[1].TenantId);
        Assert.Equal(1, Probe.Runs[1].Context.Attempt);
    }

    [Fact]
    public async Task Handles_a_replay_once_when_two_administrators_replay_at_the_same_moment()
    {
        await StartAsync();
        Rejecting("order-42");
        var jobId = await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();
        Probe.Outcome = _ => JobOutcome.Succeeded;

        var results = await Task.WhenAll(
            Task.Run(() => DeadJobs.ReplayAsync(jobId, Cancel), Cancel),
            Task.Run(() => DeadJobs.ReplayAsync(jobId, Cancel), Cancel));
        await Host.RunDueJobsAsync();

        Assert.Single(results, replayed => replayed);
        Assert.Equal(2, Probe.Runs.Count);
    }

    [Fact]
    public async Task Discards_a_dead_job_once_and_never_runs_it()
    {
        await StartAsync();
        Rejecting("order-42");
        var jobId = await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();

        Assert.True(await DeadJobs.DiscardAsync(jobId, Cancel));
        Assert.False(await DeadJobs.DiscardAsync(jobId, Cancel));
        await Host.RunDueJobsAsync();

        Assert.Empty(await DeadJobs.ListAsync(10, Cancel));
        Assert.Single(Probe.Runs);
        Assert.False(await DeadJobs.ReplayAsync(jobId, Cancel));
    }
}
