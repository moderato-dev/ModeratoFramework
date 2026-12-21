using System.Collections.Concurrent;
using System.Diagnostics;

namespace Moderato.Messaging.Tests.Fixtures;

/// <summary>
/// Records the stopped activities of the messaging source. Listeners are global: filter on your own trace ID.
/// </summary>
public sealed class ActivityRecorder : IDisposable
{
    private readonly ConcurrentQueue<Activity> _stopped = new();
    private readonly ActivityListener _listener;

    public ActivityRecorder()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == MessagingTelemetry.ActivitySourceName,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _stopped.Enqueue,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public IReadOnlyList<Activity> InTrace(ActivityTraceId traceId, string operationName) =>
        [.. _stopped.Where(activity => activity.TraceId == traceId && activity.OperationName == operationName)];

    public void Dispose() => _listener.Dispose();
}
