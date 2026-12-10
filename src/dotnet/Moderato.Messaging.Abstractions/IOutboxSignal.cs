namespace Moderato.Messaging.Abstractions;

/// <summary>
/// The in-process "nudge": wakes the outbox relay so a committed message does not wait for the next poll.
/// Outbox stores call it after a commit that appended messages; polling still covers other processes and lost signals.
/// </summary>
public interface IOutboxSignal
{
    /// <summary>Wakes the relay; cheap, never blocks, safe to call from any thread.</summary>
    void Notify();
}
