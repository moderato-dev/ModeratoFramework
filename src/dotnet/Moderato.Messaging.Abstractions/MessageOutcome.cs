using System.Globalization;
using Moderato.Results;

namespace Moderato.Messaging.Abstractions;

/// <summary>
/// The result of an <see cref="IIntegrationEventHandler{TEvent}"/>: explicit and never ignorable (<see cref="MustUseAttribute"/>),
/// so a business failure is never dropped silently. Build it from a save with
/// <c>saved.Match(() =&gt; MessageOutcome.Handled, MessageOutcome.Retry)</c>.
/// </summary>
[MustUse]
public readonly record struct MessageOutcome
{
    private MessageOutcome(MessageOutcomeKind kind, DomainError? error)
    {
        Kind = kind;
        Error = error;
    }

    /// <summary>The message was handled.</summary>
    public static MessageOutcome Handled { get; } = new(MessageOutcomeKind.Handled, null);

    /// <summary>What to do with the message; <see cref="MessageOutcomeKind.None"/> for <c>default</c>.</summary>
    public MessageOutcomeKind Kind { get; }

    /// <summary>The error of <see cref="MessageOutcomeKind.Retry"/> and <see cref="MessageOutcomeKind.Rejected"/>; otherwise <see langword="null"/>.</summary>
    public DomainError? Error { get; }

    /// <summary>A retryable business outcome, e.g. <see cref="ConcurrencyConflictError"/>: the handler runs again in a fresh scope (reload).</summary>
    /// <typeparam name="TError">A <see cref="DomainError"/> or a union of them.</typeparam>
    /// <param name="error">The error.</param>
    /// <returns>The outcome.</returns>
    public static MessageOutcome Retry<TError>(TError error)
        where TError : notnull => new(MessageOutcomeKind.Retry, DomainError.From(error));

    /// <summary>A permanent business outcome: the message can never be handled; it is dead-lettered with the error, not retried.</summary>
    /// <typeparam name="TError">A <see cref="DomainError"/> or a union of them.</typeparam>
    /// <param name="error">The error.</param>
    /// <returns>The outcome.</returns>
    public static MessageOutcome Reject<TError>(TError error)
        where TError : notnull => new(MessageOutcomeKind.Rejected, DomainError.From(error));

    /// <summary><c>Handled</c>, <c>Retry(error)</c>, <c>Rejected(error)</c> or <c>None</c>.</summary>
    /// <returns>The description.</returns>
    public override string ToString() =>
        Error is null ? Kind.ToString() : string.Create(CultureInfo.InvariantCulture, $"{Kind}({Error})");
}
