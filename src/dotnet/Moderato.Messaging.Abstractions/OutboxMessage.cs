namespace Moderato.Messaging.Abstractions;

/// <summary>A leased outbox message.</summary>
/// <param name="Envelope">The message as appended.</param>
/// <param name="FailedAttempts">Failed attempts so far (0 on the first lease); drives the backoff and the dead-letter limit.</param>
public sealed record OutboxMessage(MessageEnvelope Envelope, int FailedAttempts);
