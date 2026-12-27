namespace Moderato.Jobs.Abstractions;

/// <summary>A job that will not run any more, as the operator sees it. Carries no arguments: that is
/// <see cref="IDeadJobs.GetContentAsync"/>, so a separate permission can guard it.</summary>
/// <param name="Id">The job ID.</param>
/// <param name="Type">The registered job name (<c>reservations.expire-hold</c>).</param>
/// <param name="At">When it died.</param>
/// <param name="Error">Why it died; can repeat field values, so show it with care.</param>
/// <param name="Attempts">The attempts made.</param>
/// <param name="Source">The module that owns the job (the part of the name before the first dot).</param>
/// <param name="TenantId">The tenant of the job; <see langword="null"/> = host scope.</param>
public sealed record DeadJobEntry(
    string Id,
    string Type,
    DateTimeOffset At,
    string Error,
    int Attempts,
    string Source,
    string? TenantId
);

/// <summary>The arguments of a dead job.</summary>
/// <param name="Id">The job ID.</param>
/// <param name="Body">The arguments as JSON.</param>
public sealed record DeadJobContent(
    string Id,
    string Body
);

/// <summary>The dead jobs of the job adapter of the host (Hangfire failed jobs, memory): list, replay, discard. A
/// replay runs in the tenant of the job (its captured context) and is handled once, also when two callers replay at
/// the same moment.</summary>
public interface IDeadJobs
{
    /// <summary>Lists dead jobs, oldest first; without arguments.</summary>
    /// <param name="take">The most entries to return.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<IReadOnlyList<DeadJobEntry>> ListAsync(int take, CancellationToken cancellationToken);

    /// <summary>Reads the arguments of one dead job.</summary>
    /// <returns>The content; <see langword="null"/> when there is no such dead job.</returns>
    Task<DeadJobContent?> GetContentAsync(string id, CancellationToken cancellationToken);

    /// <summary>Runs the job again, from the first attempt.</summary>
    /// <returns><see langword="true"/> for the one caller that replayed it; <see langword="false"/> when it is unknown
    /// or already handled.</returns>
    Task<bool> ReplayAsync(string id, CancellationToken cancellationToken);

    /// <summary>Removes the job for good.</summary>
    /// <returns><see langword="true"/> for the one caller that discarded it; <see langword="false"/> when it is
    /// unknown or already handled.</returns>
    Task<bool> DiscardAsync(string id, CancellationToken cancellationToken);
}
