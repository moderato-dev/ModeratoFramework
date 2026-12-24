using System.Text.Json;
using Moderato.Context;
using Moderato.Jobs.Abstractions;
using Moderato.Jobs.Tests.Fixtures;

namespace Moderato.Jobs.Tests;

public sealed class SchedulingAJob : IAsyncDisposable
{
    private static readonly CancellationToken Cancel = TestContext.Current.CancellationToken;

    private readonly JobsTestHost _host = JobsTestHost.Create(jobs => jobs.AddJob<SendReceiptJob>());

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    private static SendReceiptArgs Receipt => new(new OrderId(42));

    [Fact]
    public async Task Hands_the_adapter_the_arguments_as_json_with_ids_as_their_raw_value()
    {
        await _host.InScopeAsync(scheduler => scheduler.EnqueueAsync(Receipt, Cancel));

        Assert.Equal("""{"orderId":42}""", Assert.Single(_host.Backend.Enqueued).Envelope.ArgsJson);
    }

    [Fact]
    public async Task Writes_the_arguments_with_the_json_options_of_the_host()
    {
        await using var host = JobsTestHost.Create(
            jobs => jobs.AddJob<SendReceiptJob>(),
            builder => builder.ConfigureJson(o => o.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower));

        await host.InScopeAsync(scheduler => scheduler.EnqueueAsync(Receipt, Cancel));

        Assert.Equal("""{"order_id":42}""", Assert.Single(host.Backend.Enqueued).Envelope.ArgsJson);
    }

    [Fact]
    public async Task Returns_the_job_id_of_the_adapter()
    {
        var jobId = await _host.InScopeAsync(scheduler => scheduler.EnqueueAsync(Receipt, Cancel));

        Assert.Equal("job-1", jobId);
    }

    [Fact]
    public async Task Enqueues_to_run_as_soon_as_possible_scheduled_for_now()
    {
        await _host.InScopeAsync(scheduler => scheduler.EnqueueAsync(Receipt, Cancel));

        var job = Assert.Single(_host.Backend.Enqueued);
        Assert.Null(job.RunAt);
        Assert.Equal(JobsTestHost.Start, job.Envelope.ScheduledFor);
    }

    [Fact]
    public async Task Schedules_at_the_requested_time()
    {
        var runAt = JobsTestHost.Start.AddMinutes(15);

        await _host.InScopeAsync(scheduler => scheduler.ScheduleAsync(Receipt, runAt, Cancel));

        var job = Assert.Single(_host.Backend.Enqueued);
        Assert.Equal(runAt, job.RunAt);
        Assert.Equal(runAt, job.Envelope.ScheduledFor);
    }

    [Fact]
    public async Task Runs_a_job_scheduled_in_the_past_as_soon_as_possible()
    {
        await _host.InScopeAsync(
            scheduler => scheduler.ScheduleAsync(Receipt, JobsTestHost.Start.AddMinutes(-5), Cancel));

        var job = Assert.Single(_host.Backend.Enqueued);
        Assert.Null(job.RunAt);
        Assert.Equal(JobsTestHost.Start, job.Envelope.ScheduledFor);
    }

    [Fact]
    public async Task Captures_the_context_of_the_scheduling_scope()
    {
        await _host.InScopeAsync(
            scheduler => scheduler.EnqueueAsync(Receipt, Cancel),
            tenant: TestTenants.Acme,
            user: "user-7");

        var context = Assert.Single(_host.Backend.Enqueued).Envelope.Context;
        Assert.Equal(TestTenants.Acme, context[ContextHeaders.TenantId]);
        Assert.Equal("user-7", context[ContextHeaders.UserId]);
    }

    [Fact]
    public async Task Scopes_the_deduplication_key_by_tenant_and_job_name()
    {
        await _host.InScopeAsync(
            scheduler => scheduler.EnqueueAsync(Receipt, JobOptions.Deduplicate("order-42"), Cancel),
            tenant: TestTenants.Acme);
        await _host.InScopeAsync(
            scheduler => scheduler.ScheduleAsync(
                Receipt,
                JobsTestHost.Start.AddHours(1),
                JobOptions.Deduplicate("order-42"),
                Cancel));

        Assert.Equal(
            [$"{TestTenants.Acme}/shop.send-receipt/order-42", "-/shop.send-receipt/order-42"],
            _host.Backend.Enqueued.Select(j => j.DeduplicationKey));
    }

    [Fact]
    public async Task Passes_no_deduplication_key_without_one()
    {
        await _host.InScopeAsync(scheduler => scheduler.EnqueueAsync(Receipt, Cancel));

        Assert.Null(Assert.Single(_host.Backend.Enqueued).DeduplicationKey);
    }

    [Fact]
    public async Task Rejects_arguments_without_a_registered_job()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _host.InScopeAsync(scheduler => scheduler.EnqueueAsync(new NightlyCleanupArgs(10), Cancel)));

        Assert.Contains(nameof(NightlyCleanupArgs), exception.Message, StringComparison.Ordinal);
        Assert.Empty(_host.Backend.Enqueued);
    }

    [Fact]
    public async Task Cancels_through_the_adapter()
    {
        var isCancelled = await _host.InScopeAsync(scheduler => scheduler.CancelAsync("job-9", Cancel));

        Assert.True(isCancelled);
        Assert.Equal(["job-9"], _host.Backend.Cancelled);
    }
}
