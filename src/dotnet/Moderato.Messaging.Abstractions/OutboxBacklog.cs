namespace Moderato.Messaging.Abstractions;

/// <summary>The size of one module's outbox.</summary>
/// <param name="PendingCount">Messages not sent and not dead-lettered (leased ones included).</param>
/// <param name="DeadLetteredCount">Messages that will not be retried; need an operator.</param>
/// <param name="OldestPendingAt">The <see cref="MessageEnvelope.OccurredAt"/> of the oldest pending message; <see langword="null"/> when none.</param>
public readonly record struct OutboxBacklog(int PendingCount, int DeadLetteredCount, DateTimeOffset? OldestPendingAt);
