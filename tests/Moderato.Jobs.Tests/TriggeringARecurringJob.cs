using Microsoft.Extensions.Logging;
using Moderato.Context;
using Moderato.Jobs.Abstractions;
using Moderato.Jobs.Tests.Fixtures;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Jobs.Tests;

public sealed class TriggeringARecurringJob : IAsyncDisposable
{
    private static readonly CancellationToken Cancel = TestContext.Current.CancellationToken;

    private static readonly DateTimeOffset Occurrence = JobsTestHost.Start.AddMinutes(5);

    private static readonly RecurringJobDefinition Cleanup = new(
        "shop.nightly-cleanup",
        "shop.nightly-cleanup",
        """{"batchSize":100}""",
        "0 3 * * *",
        "Europe/Brussels",
        RecurringScope.Host);

    private static readonly RecurringJobDefinition Prices = new(
        "shop.recalculate-prices",
        "shop.recalculate-prices",
        "{}",
        "*/5 * * * *",
        "Etc/UTC",
        RecurringScope.PerTenant);

    private readonly JobsTestHost _host = JobsTestHost.Create(jobs => jobs
        .AddJob<NightlyCleanupJob>()
        .AddJob<RecalculatePricesJob>());

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    [Fact]
    public async Task Enqueues_one_job_in_host_scope_for_a_host_occurrence()
    {
        await _host.Executor.TriggerRecurringAsync(Cleanup, Occurrence, Cancel);

        var job = Assert.Single(_host.Backend.Enqueued);
        Assert.Equal(
            new JobEnvelope("shop.nightly-cleanup", """{"batchSize":100}""", job.Envelope.Context, Occurrence),
            job.Envelope);
        Assert.False(job.Envelope.Context.ContainsKey(ContextHeaders.TenantId));
        Assert.Null(job.RunAt);
    }

    [Fact]
    public async Task Tells_the_job_which_user_added_the_schedule()
    {
        await _host.Executor.TriggerRecurringAsync(
            Prices with { TriggeredByUserId = "user-42" },
            Occurrence,
            Cancel);

        Assert.All(
            _host.Backend.Enqueued,
            job => Assert.Equal("user-42", job.Envelope.Context[ContextHeaders.TriggeredByUserId]));
    }

    [Fact]
    public async Task Keeps_executions_from_overlapping_with_a_deduplication_key_per_recurring_job()
    {
        await _host.Executor.TriggerRecurringAsync(Cleanup, Occurrence, Cancel);

        Assert.Equal("-/recurring/shop.nightly-cleanup", Assert.Single(_host.Backend.Enqueued).DeduplicationKey);
    }

    [Fact]
    public async Task Enqueues_one_job_per_tenant_with_that_tenant_and_its_own_deduplication_key()
    {
        await _host.Executor.TriggerRecurringAsync(Prices, Occurrence, Cancel);

        Assert.Equal(
            [TestTenants.Acme, TestTenants.Globex],
            _host.Backend.Enqueued.Select(j => j.Envelope.Context[ContextHeaders.TenantId]));
        Assert.Equal(
            [
                $"{TestTenants.Acme}/recurring/shop.recalculate-prices",
                $"{TestTenants.Globex}/recurring/shop.recalculate-prices"
            ],
            _host.Backend.Enqueued.Select(j => j.DeduplicationKey));
        Assert.All(_host.Backend.Enqueued, j => Assert.Equal(Occurrence, j.Envelope.ScheduledFor));
    }

    [Fact]
    public async Task Reads_the_tenants_at_every_occurrence()
    {
        await _host.Executor.TriggerRecurringAsync(Prices, Occurrence, Cancel);
        _host.Tenants.Tenants.Add(new TenantInfo(
            TenantId.Parse(TestTenants.Initech, null),
            TenantSlug.From("initech"),
            "Initech"));

        await _host.Executor.TriggerRecurringAsync(Prices, Occurrence.AddMinutes(5), Cancel);

        Assert.Equal(5, _host.Backend.Enqueued.Count);
        Assert.Equal(TestTenants.Initech, _host.Backend.Enqueued[^1].Envelope.Context[ContextHeaders.TenantId]);
    }

    [Fact]
    public async Task Still_enqueues_the_other_tenants_when_one_fails()
    {
        _host.Backend.IsFailingFor = envelope => envelope.Context[ContextHeaders.TenantId] == TestTenants.Acme;

        await _host.Executor.TriggerRecurringAsync(Prices, Occurrence, Cancel);

        var enqueued = Assert.Single(_host.Backend.Enqueued);
        Assert.Equal(TestTenants.Globex, enqueued.Envelope.Context[ContextHeaders.TenantId]);
        var error = Assert.Single(_host.Logs.Entries, e => e.Level == LogLevel.Error);
        Assert.Equal(TestTenants.Acme, error.Values["TenantId"]?.ToString());
        Assert.Equal("acme", error.Values["TenantSlug"]);
    }

    [Fact]
    public async Task Ignores_an_occurrence_of_a_job_that_is_no_longer_registered()
    {
        await _host.Executor.TriggerRecurringAsync(Cleanup with { JobName = "shop.removed-job" }, Occurrence, Cancel);

        Assert.Empty(_host.Backend.Enqueued);
        Assert.Single(_host.Logs.Entries, e => e.Level == LogLevel.Warning);
    }

    [Fact]
    public void Computes_the_next_occurrence_in_its_time_zone() =>
        Assert.Equal(
            new DateTimeOffset(2026, 6, 2, 3, 0, 0, TimeSpan.FromHours(2)),
            Cleanup.GetNextOccurrence(JobsTestHost.Start));
}
