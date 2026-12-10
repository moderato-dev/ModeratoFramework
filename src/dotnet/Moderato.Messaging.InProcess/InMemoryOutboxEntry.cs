using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.InProcess;

/// <summary>A snapshot of one message in an <see cref="InMemoryOutboxStore"/>, for assertions in tests.</summary>
/// <param name="Envelope">The message.</param>
/// <param name="State">Pending, sent or dead-lettered.</param>
/// <param name="FailedAttempts">Failed attempts so far.</param>
/// <param name="LastError">The last error; <see langword="null"/> before the first failure.</param>
/// <param name="RetryAt">The next attempt; <see langword="null"/> when not failed or dead-lettered.</param>
public sealed record InMemoryOutboxEntry(MessageEnvelope Envelope, OutboxEntryState State, int FailedAttempts, string? LastError, DateTimeOffset? RetryAt);
