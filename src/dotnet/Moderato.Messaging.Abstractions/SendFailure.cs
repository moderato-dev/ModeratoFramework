namespace Moderato.Messaging.Abstractions;

/// <summary>A message an <see cref="IMessageTransport"/> could not send.</summary>
/// <param name="MessageId">The message.</param>
/// <param name="Error">Why, for the outbox row and the logs; no personal data.</param>
/// <param name="IsPermanent">Retrying cannot help (rejected, too large): dead-letter now instead of backing off.</param>
public sealed record SendFailure(Guid MessageId, string Error, bool IsPermanent = false);
