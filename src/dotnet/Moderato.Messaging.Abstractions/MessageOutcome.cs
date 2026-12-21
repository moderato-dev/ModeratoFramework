using System.Globalization;
using Moderato.Results;

namespace Moderato.Messaging.Abstractions;

/// <summary>
/// The result of an <see cref="IIntegrationEventHandler{TEvent}"/>: explicit and never ignorable
/// (<see cref="MustUseAttribute"/>), so a business failure is never dropped silently. Build it from a result with
/// <c>result.Match(() =&gt; MessageOutcome.Handled, MessageOutcome.From)</c> (by error kind), or override single errors
/// in a switch.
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

    /// <summary>
    /// The error of <see cref="MessageOutcomeKind.Retry"/> and <see cref="MessageOutcomeKind.Rejected"/>; otherwise
    /// <see langword="null"/>.
    /// </summary>
    public DomainError? Error { get; }

    /// <summary>
    /// The outcome of an error by its kind: <c>ConcurrencyError</c> retries (fresh scope, reload), every other kind is
    /// rejected (dead-lettered): it would fail the same way again. So is <see cref="StaleVersionError"/>: a retry reads
    /// the same expected version from the message.
    /// </summary>
    /// <typeparam name="TError">A <see cref="DomainError"/> or a union of them.</typeparam>
    /// <param name="error">The error.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="ArgumentException">The error derives from no error kind (MOD0107), or is not a domain
    /// error.</exception>
    public static MessageOutcome From<TError>(TError error)
        where TError : notnull
    {
        var domainError = DomainError.From(error);
        return domainError switch
        {
            StaleVersionError => new(MessageOutcomeKind.Rejected, domainError),
            ConcurrencyError => new(MessageOutcomeKind.Retry, domainError),
            NotFoundError or InvalidReferenceError or StateConflictError or RuleViolationError or InvalidError => new(
                MessageOutcomeKind.Rejected,
                domainError),
            _ => throw new ArgumentException(
                $"{domainError.GetType().Name} derives from no error kind (NotFoundError, InvalidReferenceError, "
                + "StateConflictError, RuleViolationError, InvalidError, ConcurrencyError): MOD0107.",
                nameof(error)),
        };
    }

    /// <summary>
    /// A retryable business outcome, e.g. <see cref="ConcurrencyConflictError"/>: the handler runs again in a fresh
    /// scope (reload).
    /// </summary>
    /// <typeparam name="TError">A <see cref="DomainError"/> or a union of them.</typeparam>
    /// <param name="error">The error.</param>
    /// <returns>The outcome.</returns>
    public static MessageOutcome Retry<TError>(TError error)
        where TError : notnull => new(MessageOutcomeKind.Retry, DomainError.From(error));

    /// <summary>
    /// A permanent business outcome: the message can never be handled; it is dead-lettered with the error, not retried.
    /// </summary>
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
