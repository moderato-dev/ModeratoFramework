namespace Moderato.Jobs.InMemory;

/// <summary>A pending job of the in-memory adapter: scheduled, enqueued, running or waiting for a retry.</summary>
/// <param name="Id">The job ID.</param>
/// <param name="Envelope">The stored job; <see cref="JobEnvelope.Name"/> and <see cref="JobEnvelope.ArgsJson"/> for
/// assertions.</param>
/// <param name="DueAt">When its next attempt runs.</param>
/// <param name="Attempt">The number of its next (or running) attempt.</param>
/// <param name="DeduplicationKey">Its deduplication key, if any.</param>
/// <param name="IsRunning">Whether an attempt is running.</param>
/// <param name="LastError">The error of the last failed attempt, if any.</param>
public sealed record ScheduledJob(
    string Id,
    JobEnvelope Envelope,
    DateTimeOffset DueAt,
    int Attempt,
    string? DeduplicationKey,
    bool IsRunning,
    string? LastError
)
{
    /// <summary>The job name.</summary>
    public string Name => Envelope.Name;
}
