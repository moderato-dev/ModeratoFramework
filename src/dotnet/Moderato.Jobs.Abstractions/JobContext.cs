namespace Moderato.Jobs.Abstractions;

/// <summary>What a running job knows about its execution.</summary>
/// <param name="JobId">The adapter's job ID (the one <see cref="IJobScheduler"/> returned); the same for every
/// attempt.</param>
/// <param name="Name">The registered job name (<c>reservations.expire-hold</c>).</param>
/// <param name="Attempt">The attempt, starting at 1.</param>
/// <param name="ScheduledFor">When the job was due: enqueue time, the requested run time or the recurring
/// occurrence.</param>
public sealed record JobContext(
    string JobId,
    string Name,
    int Attempt,
    DateTimeOffset ScheduledFor
);
