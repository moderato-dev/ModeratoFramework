namespace Moderato.Messaging.Abstractions;

/// <summary>
/// The dead letters of one store or transport (EF Core outbox of a module, a Service Bus subscription, memory): list,
/// replay, discard. Several are registered (<c>IEnumerable&lt;IDeadLetters&gt;</c>), whatever the transport. A replay
/// runs in the tenant of the message (its captured context) and is handled once, also when two callers replay at the
/// same moment.
/// </summary>
public interface IDeadLetters
{
    /// <summary>Lists dead letters, oldest first; without content.</summary>
    /// <param name="take">The most entries to return.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<IReadOnlyList<DeadLetterEntry>> ListAsync(int take, CancellationToken cancellationToken);

    /// <summary>Reads the content of one dead letter.</summary>
    /// <returns>The content; <see langword="null"/> when this store has no such dead letter.</returns>
    Task<DeadLetterContent?> GetContentAsync(string id, CancellationToken cancellationToken);

    /// <summary>Delivers the message again, from the start (attempts reset).</summary>
    /// <returns><see langword="true"/> for the one caller that replayed it; <see langword="false"/> when it is unknown
    /// here or already handled.</returns>
    Task<bool> ReplayAsync(string id, CancellationToken cancellationToken);

    /// <summary>Removes the message for good.</summary>
    /// <returns><see langword="true"/> for the one caller that discarded it; <see langword="false"/> when it is unknown
    /// here or already handled.</returns>
    Task<bool> DiscardAsync(string id, CancellationToken cancellationToken);
}
