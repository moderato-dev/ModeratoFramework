namespace Moderato.Messaging.Abstractions;

/// <summary>What a <see cref="MessageOutcome"/> asks the pump to do.</summary>
public enum MessageOutcomeKind
{
    /// <summary><c>default(MessageOutcome)</c>: no outcome; treated as a bug (exception, redelivered).</summary>
    None,

    /// <summary>Done: the inbox records the message.</summary>
    Handled,

    /// <summary>
    /// A retryable business outcome (concurrency conflict): run the handler again in a fresh scope, a bounded number of
    /// times.
    /// </summary>
    Retry,

    /// <summary>Can never succeed: not retried, dead-lettered with the error.</summary>
    Rejected,
}
