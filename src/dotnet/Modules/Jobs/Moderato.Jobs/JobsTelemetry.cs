namespace Moderato.Jobs;

/// <summary>
/// Names of the jobs' activity source, meter, instruments and tags. OpenTelemetry: <c>AddSource</c> and <c>AddMeter</c>
/// with these names.
/// </summary>
public static class JobsTelemetry
{
    /// <summary>The activity source.</summary>
    public const string ActivitySourceName = "Moderato.Jobs";

    /// <summary>The meter.</summary>
    public const string MeterName = "Moderato.Jobs";

    /// <summary>One attempt (<c>Consumer</c>), child of the trace captured at schedule time.</summary>
    public const string ExecuteActivityName = "job.execute";

    /// <summary>One recurring occurrence enqueueing its jobs (<c>Internal</c>).</summary>
    public const string TriggerActivityName = "job.trigger";

    /// <summary>Counter: attempts that succeeded.</summary>
    public const string ExecutedInstrument = "moderato.jobs.executed";

    /// <summary>Counter: attempts that failed (retried or dead).</summary>
    public const string FailedInstrument = "moderato.jobs.failed";

    /// <summary>Counter: failed attempts that will be retried.</summary>
    public const string RetriedInstrument = "moderato.jobs.retried";

    /// <summary>Counter: jobs that will never run again.</summary>
    public const string DeadInstrument = "moderato.jobs.dead";

    /// <summary>Histogram: duration of an attempt in seconds, tagged with the outcome.</summary>
    public const string DurationInstrument = "moderato.jobs.duration";

    /// <summary>Tag: the job name.</summary>
    public const string JobNameTag = "job.name";

    /// <summary>Tag: the job ID.</summary>
    public const string JobIdTag = "job.id";

    /// <summary>Tag: the attempt.</summary>
    public const string AttemptTag = "job.attempt";

    /// <summary>Tag: <c>succeeded</c>, <c>retry</c>, <c>dead</c> or <c>interrupted</c>.</summary>
    public const string OutcomeTag = "job.outcome";

    /// <summary>Tag: the recurring job ID.</summary>
    public const string RecurringIdTag = "job.recurring_id";
}
