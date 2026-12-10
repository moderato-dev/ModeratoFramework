using System.Runtime.CompilerServices;

namespace Moderato.Results;

/// <summary>
/// An expected business failure. Derive a sealed record per error, with typed parameters:
/// <c>public sealed record MaxAccountsReachedError(int Actual, int Maximum) : DomainError("accounts.max-reached");</c>
/// </summary>
/// <param name="Code">Stable code <c>area.code</c>; also the translation key.</param>
public abstract record DomainError(string Code)
{
    /// <summary>Stable code <c>area.code</c>; also the translation key.</summary>
    public string Code { get; } = !string.IsNullOrWhiteSpace(Code)
        ? Code
        : throw new ArgumentException("A domain error needs a code (area.code).", nameof(Code));

    /// <summary>
    /// Reads any error as a <see cref="DomainError"/>: the error itself, or the case a union holds (also a union in a union).
    /// For generic handling such as ProblemDetails and logging; map specific errors with an exhaustive switch instead.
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
public sealed record ConcurrencyConflictError() : DomainError("concurrency.conflict");
