using Moderato.Context;
using Moderato.Jobs.Abstractions;
using Moderato.Jobs.Tests.Fixtures;

namespace Moderato.Jobs.Tests;

public sealed class ExecutingAJob : IAsyncDisposable
{
    private static readonly CancellationToken Cancel = TestContext.Current.CancellationToken;

    private JobsTestHost _host = JobsTestHost.Create(jobs => jobs.AddJob<SendReceiptJob, SendReceiptArgs>("shop.send-receipt"));

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    private async Task<JobEnvelope> ScheduleAsync()
    {
        await _host.InScopeAsync(scheduler => scheduler.ScheduleAsync(new SendReceiptArgs(new OrderId(42)), JobsTestHost.Start.AddMinutes(5), Cancel));
        return _host.Backend.Enqueued[^1].Envelope;
    }

    private async Task<JobOutcome> ExecuteAsync(int attempt = 1, CancellationToken? cancellationToken = null) =>
        await _host.Executor.ExecuteAsync(await ScheduleAsync(), "job-1", attempt, cancellationToken ?? Cancel);

    private void Failing(Exception exception) => _host.Probe.Script = (_, _) => throw exception;

    [Fact]
    public async Task Runs_the_job_with_its_arguments_and_context()
    {
        var outcome = await ExecuteAsync(attempt: 3);

        var run = Assert.Single(_host.Probe.Runs);
        Assert.Equal(new SendReceiptArgs(new OrderId(42)), run.Args);
        Assert.Equal(new JobContext("job-1", "shop.send-receipt", 3, JobsTestHost.Start.AddMinutes(5)), run.Context);
        Assert.Equal(JobOutcome.Succeeded, outcome);
    }

    [Fact]
    public async Task Runs_every_execution_in_a_new_scope()
    {
        Assert.Equal(JobOutcome.Succeeded, await ExecuteAsync());
        Assert.Equal(JobOutcome.Succeeded, await ExecuteAsync());

        Assert.NotSame(_host.Probe.Runs[0].Scope, _host.Probe.Runs[1].Scope);
    }

    [Fact]
    public async Task Retries_a_failed_attempt_after_the_backoff_delay()
    {
        Failing(new InvalidOperationException("Mail server down."));

        var outcome = await ExecuteAsync(attempt: 2);

        Assert.Equal(JobOutcomeKind.Retry, outcome.Kind);
        Assert.Equal(TimeSpan.FromMinutes(1), outcome.RetryAfter);
        Assert.Equal("System.InvalidOperationException: Mail server down.", outcome.Error);
    }

    [Fact]
    public async Task Spreads_the_retry_delay_with_the_configured_random_source()
    {
        await _host.DisposeAsync();
        _host = JobsTestHost.Create(jobs => jobs.AddJob<SendReceiptJob, SendReceiptArgs>("shop.send-receipt"), host => host.RandomSource = () => 0);
        Failing(new InvalidOperationException("Mail server down."));

        var outcome = await ExecuteAsync();

        Assert.Equal(TimeSpan.FromSeconds(24), outcome.RetryAfter);
    }

    [Fact]
    public async Task Is_dead_after_the_last_attempt_with_the_error()
    {
        Failing(new InvalidOperationException("Mail server down."));

        var outcome = await ExecuteAsync(attempt: JobRetryPolicy.Default.MaxAttempts);

        Assert.Equal(JobOutcome.Dead("System.InvalidOperationException: Mail server down."), outcome);
    }

    [Fact]
    public async Task Uses_the_retry_policy_registered_with_the_job()
    {
        await _host.DisposeAsync();
        _host = JobsTestHost.Create(jobs => jobs.AddJob<SendReceiptJob, SendReceiptArgs>("shop.send-receipt", JobRetryPolicy.Default with { MaxAttempts = 2 }));
        Failing(new InvalidOperationException("Mail server down."));

        var outcome = await ExecuteAsync(attempt: 2);

        Assert.Equal(JobOutcomeKind.Dead, outcome.Kind);
    }

    [Fact]
    public async Task Uses_the_default_retry_policy_configured_for_the_host()
    {
        await _host.DisposeAsync();
        _host = JobsTestHost.Create(
            jobs => jobs.AddJob<SendReceiptJob, SendReceiptArgs>("shop.send-receipt"),
            host => host.DefaultRetryPolicy = JobRetryPolicy.Default with { InitialDelay = TimeSpan.FromSeconds(5) });
        Failing(new InvalidOperationException("Mail server down."));

        var outcome = await ExecuteAsync();

        Assert.Equal(TimeSpan.FromSeconds(5), outcome.RetryAfter);
    }

    [Fact]
    public async Task Is_dead_at_once_when_the_job_reports_a_permanent_failure()
    {
        Failing(new PermanentJobFailureException("Order 42 no longer exists."));

        var outcome = await ExecuteAsync(attempt: 1);

        Assert.Equal(JobOutcome.Dead("Order 42 no longer exists."), outcome);
    }

    [Fact]
    public async Task Is_interrupted_without_failing_when_the_host_shuts_down()
    {
        using var shutdown = new CancellationTokenSource();
        _host.Probe.Script = async (_, token) =>
        {
            await shutdown.CancelAsync();
            token.ThrowIfCancellationRequested();
        };

        var outcome = await ExecuteAsync(cancellationToken: shutdown.Token);

        Assert.Equal(JobOutcome.Interrupted, outcome);
    }

    [Fact]
    public async Task Retries_a_cancellation_that_is_not_the_shutdown()
    {
        Failing(new TaskCanceledException("HTTP timeout."));

        var outcome = await ExecuteAsync();

        Assert.Equal(JobOutcomeKind.Retry, outcome.Kind);
    }

    [Fact]
    public async Task Is_dead_when_no_job_is_registered_with_the_name()
    {
        var envelope = await ScheduleAsync() with { Name = "shop.removed-job" };

        var outcome = await _host.Executor.ExecuteAsync(envelope, "job-1", 1, Cancel);

        Assert.Equal(JobOutcomeKind.Dead, outcome.Kind);
        Assert.Contains("shop.removed-job", outcome.Error, StringComparison.Ordinal);
        Assert.Empty(_host.Probe.Runs);
    }

    [Fact]
    public async Task Is_dead_when_the_arguments_cannot_be_read()
    {
        var envelope = await ScheduleAsync() with { ArgsJson = """{"orderId":"not a number"}""" };

        var outcome = await _host.Executor.ExecuteAsync(envelope, "job-1", 1, Cancel);

        Assert.Equal(JobOutcomeKind.Dead, outcome.Kind);
        Assert.Empty(_host.Probe.Runs);
    }

    [Fact]
    public async Task Is_dead_when_the_context_cannot_be_restored()
    {
        var envelope = await ScheduleAsync() with { Context = new Dictionary<string, string> { [ContextHeaders.TenantId] = "Not A Tenant" } };

        var outcome = await _host.Executor.ExecuteAsync(envelope, "job-1", 1, Cancel);

        Assert.Equal(JobOutcomeKind.Dead, outcome.Kind);
        Assert.Empty(_host.Probe.Runs);
    }

    [Fact]
    public async Task Rejects_an_attempt_below_one()
    {
        var envelope = await ScheduleAsync();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _host.Executor.ExecuteAsync(envelope, "job-1", 0, Cancel));
    }
}
