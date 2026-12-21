using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.Context;
using Moderato.Jobs.Abstractions;
using Moderato.Jobs.Tests.Fixtures;

namespace Moderato.Jobs.Tests;

// Activity sources are process-wide: run alone so no other test class adds activities.
[Collection(nameof(ObservingJobs))]
[CollectionDefinition(nameof(ObservingJobs), DisableParallelization = true)]
public sealed class ObservingJobs : IAsyncDisposable
{
    private const string TraceParent = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01";

    private static readonly CancellationToken Cancel = TestContext.Current.CancellationToken;

    private readonly JobsTestHost _host = JobsTestHost.Create(jobs => jobs
        .AddJob<SendReceiptJob>(JobRetryPolicy.Default with { MaxAttempts = 2 }));

    private readonly List<Activity> _activities = [];
    private readonly ActivityListener _listener;
    private readonly MeterListener _meters = new();
    private readonly List<(string Instrument, double Value, Dictionary<string, object?> Tags)> _measurements = [];

    public ObservingJobs()
    {
        // Only the jobs source: the trace continues even when nobody samples Moderato.Context.
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == JobsTelemetry.ActivitySourceName,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (_activities)
                {
                    _activities.Add(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(_listener);

        var factory = _host.Provider.GetRequiredService<IMeterFactory>();
        _meters.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == JobsTelemetry.MeterName && instrument.Meter.Scope == factory)
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _meters.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags));
        _meters.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags));
        _meters.Start();
    }

    public async ValueTask DisposeAsync()
    {
        _listener.Dispose();
        _meters.Dispose();
        await _host.DisposeAsync();
    }

    private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        lock (_measurements)
        {
            _measurements.Add((instrument.Name, value, tags.ToArray().ToDictionary(t => t.Key, t => t.Value)));
        }
    }

    private static JobEnvelope Envelope(Dictionary<string, string>? context = null) =>
        new("shop.send-receipt", """{"orderId":42}""", context ?? [], JobsTestHost.Start);

    private Task<JobAttemptOutcome> ExecuteAsync(int attempt = 1, JobEnvelope? envelope = null) =>
        _host.Executor.ExecuteAsync(envelope ?? Envelope(), "job-1", attempt, Cancel);

    private double Sum(string instrument) => _measurements.Where(m => m.Instrument == instrument).Sum(m => m.Value);

    [Fact]
    public async Task Continues_the_trace_captured_at_schedule_time()
    {
        Assert.Equal(
            JobAttemptOutcome.Succeeded,
            await ExecuteAsync(envelope: Envelope(new() { [ContextHeaders.TraceParent] = TraceParent })));

        var activity = Assert.Single(_activities);
        Assert.Equal(JobsTelemetry.ExecuteActivityName, activity.OperationName);
        Assert.Equal("0af7651916cd43dd8448eb211c80319c", activity.TraceId.ToHexString());
        Assert.Equal("b7ad6b7169203331", activity.ParentSpanId.ToHexString());
        Assert.Same(activity, _host.Probe.Runs[0].Activity);
    }

    [Fact]
    public async Task Tags_the_activity_with_the_job_and_its_outcome()
    {
        Assert.Equal(JobAttemptOutcome.Succeeded, await ExecuteAsync(attempt: 1));

        var tags = Assert.Single(_activities).TagObjects.ToDictionary(t => t.Key, t => t.Value);
        Assert.Equal("shop.send-receipt", tags[JobsTelemetry.JobNameTag]);
        Assert.Equal("job-1", tags[JobsTelemetry.JobIdTag]);
        Assert.Equal(1, tags[JobsTelemetry.AttemptTag]);
        Assert.Equal("succeeded", tags[JobsTelemetry.OutcomeTag]);
    }

    [Fact]
    public async Task Marks_the_activity_of_a_failed_attempt_as_an_error()
    {
        _host.Probe.Script = (_, _) => throw new InvalidOperationException("Mail server down.");

        Assert.Equal(JobAttemptOutcomeKind.Retry, (await ExecuteAsync()).Kind);

        var activity = Assert.Single(_activities);
        Assert.Equal(ActivityStatusCode.Error, activity.Status);
        Assert.Equal("retry", activity.GetTagItem(JobsTelemetry.OutcomeTag));
    }

    [Fact]
    public async Task Counts_executed_failed_retried_and_dead_jobs()
    {
        Assert.Equal(JobAttemptOutcome.Succeeded, await ExecuteAsync());
        _host.Probe.Script = (_, _) => throw new InvalidOperationException("Mail server down.");
        Assert.Equal(JobAttemptOutcomeKind.Retry, (await ExecuteAsync(attempt: 1)).Kind);
        Assert.Equal(JobAttemptOutcomeKind.Dead, (await ExecuteAsync(attempt: 2)).Kind);

        Assert.Equal(1, Sum(JobsTelemetry.ExecutedInstrument));
        Assert.Equal(2, Sum(JobsTelemetry.FailedInstrument));
        Assert.Equal(1, Sum(JobsTelemetry.RetriedInstrument));
        Assert.Equal(1, Sum(JobsTelemetry.DeadInstrument));
        Assert.All(_measurements, m => Assert.Equal("shop.send-receipt", m.Tags[JobsTelemetry.JobNameTag]));
    }

    [Fact]
    public async Task Records_the_duration_per_outcome_in_seconds()
    {
        _host.Probe.Script = (_, _) =>
        {
            _host.Time.Advance(TimeSpan.FromMilliseconds(1500));
            return Task.CompletedTask;
        };

        Assert.Equal(JobAttemptOutcome.Succeeded, await ExecuteAsync());

        var duration = Assert.Single(_measurements, m => m.Instrument == JobsTelemetry.DurationInstrument);
        Assert.Equal(1.5, duration.Value);
        Assert.Equal("succeeded", duration.Tags[JobsTelemetry.OutcomeTag]);
    }

    [Fact]
    public async Task Logs_a_retry_as_a_warning_with_the_job_and_the_delay()
    {
        _host.Probe.Script = (_, _) => throw new InvalidOperationException("Mail server down.");

        Assert.Equal(JobAttemptOutcomeKind.Retry, (await ExecuteAsync()).Kind);

        var entry = Assert.Single(_host.Logs.Entries, e => e.Level == LogLevel.Warning);
        Assert.Equal("shop.send-receipt", entry.Values["JobName"]);
        Assert.Equal("job-1", entry.Values["JobId"]);
        Assert.Equal(TimeSpan.FromSeconds(30), entry.Values["RetryDelay"]);
        Assert.IsType<InvalidOperationException>(entry.Exception);
    }

    [Fact]
    public async Task Logs_a_dead_job_as_an_error()
    {
        _host.Probe.Script = (_, _) => throw new InvalidOperationException("Mail server down.");

        Assert.Equal(JobAttemptOutcomeKind.Dead, (await ExecuteAsync(attempt: 2)).Kind);

        var entry = Assert.Single(_host.Logs.Entries, e => e.Level == LogLevel.Error);
        Assert.Equal("shop.send-receipt", entry.Values["JobName"]);
        Assert.Equal(2, entry.Values["Attempt"]);
    }
}
