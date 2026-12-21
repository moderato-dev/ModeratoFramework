using System.Globalization;
using Moderato.Results;

namespace Moderato.Jobs.Abstractions;

/// <summary>
/// The result of <see cref="IJob{TArgs}.ExecuteAsync"/>: explicit and never ignorable (<see cref="MustUseAttribute"/>),
/// so a business failure is never dropped and never needs an exception. Build it from a result with
/// <c>result.Match(() =&gt; JobOutcome.Succeeded, JobOutcome.From)</c> (by error kind), or override single errors in a
/// switch.
/// </summary>
[MustUse]
public readonly record struct JobOutcome
{
    private JobOutcome(JobOutcomeKind kind, DomainError? error)
    {
        Kind = kind;
        Error = error;
    }

    /// <summary>The job is done.</summary>
    public static JobOutcome Succeeded { get; } = new(JobOutcomeKind.Succeeded, null);

    /// <summary>What the runtime does next; <see cref="JobOutcomeKind.None"/> for <c>default</c>.</summary>
    public JobOutcomeKind Kind { get; }

    /// <summary>
    /// The error of <see cref="JobOutcomeKind.Retry"/> and <see cref="JobOutcomeKind.Rejected"/>; otherwise
    /// <see langword="null"/>.
    /// </summary>
    public DomainError? Error { get; }

    /// <summary>
    /// The outcome of an error by its kind, as <c>MessageOutcome.From</c>: <c>ConcurrencyError</c> retries (a fresh
    /// attempt reloads), every other kind is rejected (dead at once): it would fail the same way again. So is
    /// <see cref="StaleVersionError"/>.
    /// </summary>
    /// <typeparam name="TError">A <see cref="DomainError"/> or a union of them.</typeparam>
    /// <param name="error">The error.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="ArgumentException">The error derives from no error kind (MOD0107), or is not a domain
    /// error.</exception>
    public static JobOutcome From<TError>(TError error)
        where TError : notnull
    {
        var domainError = DomainError.From(error);
        return domainError switch
        {
            StaleVersionError => new(JobOutcomeKind.Rejected, domainError),
            ConcurrencyError => new(JobOutcomeKind.Retry, domainError),
            NotFoundError or InvalidReferenceError or StateConflictError or RuleViolationError or InvalidError => new(
                JobOutcomeKind.Rejected,
                domainError),
            _ => throw new ArgumentException(
                $"{domainError.GetType().Name} derives from no error kind (NotFoundError, InvalidReferenceError, "
                + "StateConflictError, RuleViolationError, InvalidError, ConcurrencyError): MOD0107.",
                nameof(error)),
        };
    }

    /// <summary>
    /// A retryable business outcome, e.g. a concurrency conflict: the attempt fails and runs again after the retry
    /// policy's backoff.
    /// </summary>
    /// <typeparam name="TError">A <see cref="DomainError"/> or a union of them.</typeparam>
    /// <param name="error">The error.</param>
    /// <returns>The outcome.</returns>
    public static JobOutcome Retry<TError>(TError error)
        where TError : notnull => new(JobOutcomeKind.Retry, DomainError.From(error));

    /// <summary>
    /// A permanent business outcome (the thing the job works on is gone): the job is dead at once with the error, not
    /// retried.
    /// </summary>
    /// <typeparam name="TError">A <see cref="DomainError"/> or a union of them.</typeparam>
    /// <param name="error">The error.</param>
    /// <returns>The outcome.</returns>
    public static JobOutcome Reject<TError>(TError error)
        where TError : notnull => new(JobOutcomeKind.Rejected, DomainError.From(error));

    /// <summary><c>Succeeded</c>, <c>Retry(error)</c>, <c>Rejected(error)</c> or <c>None</c>.</summary>
    /// <returns>The description.</returns>
    public override string ToString() =>
        Error is null ? Kind.ToString() : string.Create(CultureInfo.InvariantCulture, $"{Kind}({Error})");
}
