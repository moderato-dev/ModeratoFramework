using System.Diagnostics.Metrics;

namespace Moderato.Jobs;

/// <summary>
/// The runtime's instruments (<see cref="JobsTelemetry"/>), from the host's <see cref="IMeterFactory"/> when
/// registered.
/// </summary>
internal sealed class JobsMetrics : IDisposable
{
    private readonly Meter _meter;
    private readonly bool _isOwned;
    private readonly Counter<long> _executed;
    private readonly Counter<long> _failed;
    private readonly Counter<long> _retried;
    private readonly Counter<long> _dead;
    private readonly Histogram<double> _duration;

    public JobsMetrics(IMeterFactory? factory)
    {
        _isOwned = factory is null;
        _meter = factory?.Create(JobsTelemetry.MeterName) ?? new Meter(JobsTelemetry.MeterName);
        _executed = _meter.CreateCounter<long>(
            JobsTelemetry.ExecutedInstrument,
            "{attempt}",
            "Job attempts that succeeded.");
        _failed = _meter.CreateCounter<long>(JobsTelemetry.FailedInstrument, "{attempt}", "Job attempts that failed.");
        _retried = _meter.CreateCounter<long>(
            JobsTelemetry.RetriedInstrument,
            "{attempt}",
            "Failed job attempts that will be retried.");
        _dead = _meter.CreateCounter<long>(JobsTelemetry.DeadInstrument, "{job}", "Jobs that will never run again.");
        _duration = _meter.CreateHistogram<double>(JobsTelemetry.DurationInstrument, "s", "Duration of a job attempt.");
    }

    public void Record(string jobName, JobAttemptOutcome outcome, bool hasFailed, TimeSpan duration)
    {
        var name = new KeyValuePair<string, object?>(JobsTelemetry.JobNameTag, jobName);
        switch (outcome.Kind)
        {
            case JobAttemptOutcomeKind.Succeeded:
                _executed.Add(1, name);
                break;
            case JobAttemptOutcomeKind.Retry:
                _retried.Add(1, name);
                break;
            case JobAttemptOutcomeKind.Dead:
                _dead.Add(1, name);
                break;
            case JobAttemptOutcomeKind.None:
            case JobAttemptOutcomeKind.Interrupted:
            default:
                break;
        }

        if (hasFailed)
        {
            _failed.Add(1, name);
        }

        _duration.Record(
            duration.TotalSeconds,
            name,
            new KeyValuePair<string, object?>(JobsTelemetry.OutcomeTag, OutcomeName(outcome.Kind)));
    }

    public static string OutcomeName(JobAttemptOutcomeKind kind) => kind switch
    {
        JobAttemptOutcomeKind.Succeeded => "succeeded",
        JobAttemptOutcomeKind.Retry => "retry",
        JobAttemptOutcomeKind.Dead => "dead",
        JobAttemptOutcomeKind.Interrupted => "interrupted",
        JobAttemptOutcomeKind.None or _ => "none",
    };

    public void Dispose()
    {
        if (_isOwned)
        {
            _meter.Dispose();
        }
    }
}
