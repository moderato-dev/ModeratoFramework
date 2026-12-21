using System.Runtime.CompilerServices;

namespace Moderato.Results;

/// <summary>
/// An expected business failure. Derive a sealed record per error from one error kind (<see cref="NotFoundError"/>,
/// <see cref="InvalidReferenceError"/>, <see cref="StateConflictError"/>, <see cref="RuleViolationError"/>,
/// <see cref="InvalidError"/>, <see cref="ConcurrencyError"/>), with typed parameters, nested in its aggregate's static
/// <c>AccountErrors</c> class: <c>public sealed record MaxReached(int Actual, int Maximum) :
/// RuleViolationError("accounts.max-reached");</c>
/// </summary>
/// <param name="Code">Stable code <c>area.code</c>; also the translation key.</param>
public abstract record DomainError(string Code)
{
    /// <summary>Stable code <c>area.code</c>; also the translation key.</summary>
    public string Code { get; } = !string.IsNullOrWhiteSpace(Code)
        ? Code
        : throw new ArgumentException("A domain error needs a code (area.code).", nameof(Code));

    /// <summary>
    /// Reads any error as a <see cref="DomainError"/>: the error itself, or the case a union holds (also a union in a
    /// union). For generic handling such as ProblemDetails and logging; map specific errors with an exhaustive switch
    /// instead.
    /// </summary>
    /// <typeparam name="TError">A <see cref="DomainError"/> or a <c>union</c> of them.</typeparam>
    /// <param name="error">The error.</param>
    /// <returns>The domain error.</returns>
    /// <exception cref="ArgumentException">The error is not a domain error, or an empty union.</exception>
    public static DomainError From<TError>(TError error)
        where TError : notnull
    {
        object? current = error;
        while (current is IUnion union)
            current = union.Value;

        return current switch
        {
            DomainError domainError => domainError,
            null => throw new ArgumentException(
                $"default({typeof(TError).Name}) holds no case, so it holds no domain error.", nameof(error)),
            _ => throw new ArgumentException($"{current.GetType().Name} is not a DomainError.", nameof(error)),
        };
    }
}

/// <summary>The aggregate changed since it was read (optimistic concurrency); HTTP 409.</summary>
public sealed record ConcurrencyConflictError() : ConcurrencyError("concurrency.conflict");

/// <summary>
/// The client's expected version (<c>If-Match</c>) is not the aggregate's current version; HTTP 412 on endpoints with
/// <c>If-Match</c>. Returned by the handler before it changes anything.
/// </summary>
/// <param name="Expected">The version the client read.</param>
/// <param name="Actual">The aggregate's current version.</param>
public sealed record StaleVersionError(long Expected, long Actual) : ConcurrencyError("concurrency.stale-version");
