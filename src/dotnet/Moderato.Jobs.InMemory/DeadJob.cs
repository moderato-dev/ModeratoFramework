namespace Moderato.Jobs.InMemory;

/// <summary>A job of the in-memory adapter that will never run again.</summary>
/// <param name="Id">The job ID.</param>
/// <param name="Envelope">The stored job.</param>
/// <param name="Attempts">The attempts made.</param>
/// <param name="Error">Why it died.</param>
/// <param name="DiedAt">When it died.</param>
public sealed record DeadJob(
    string Id,
    JobEnvelope Envelope,
    int Attempts,
    string Error,
    DateTimeOffset DiedAt
)
{
    /// <summary>The job name.</summary>
    public string Name => Envelope.Name;
}
