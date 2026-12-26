namespace Moderato.Context;

/// <summary>
/// Decides whether work captured with these headers may run now: a suspended tenant's jobs and outgoing messages wait.
/// The outbox relay and the job runtime ask every gate and ask again after <see cref="ContextGates.RecheckDelay"/>;
/// waiting costs no attempt. Register it with <c>services.AddContextGate(...)</c>.
/// </summary>
public interface IContextGate
{
    /// <summary>Whether the work may run now.</summary>
    /// <param name="headers">The captured headers (<see cref="ContextHeaders"/>).</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns><see langword="false"/>: keep the work and ask again later.</returns>
    ValueTask<bool> IsOpenAsync(IReadOnlyDictionary<string, string> headers, CancellationToken cancellationToken);
}
