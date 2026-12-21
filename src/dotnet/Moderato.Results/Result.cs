namespace Moderato.Results;

/// <summary>
/// Factories for results. Type inference cannot see the target type, so these return markers
/// (<see cref="Success"/>, <see cref="Success{T}"/>, <see cref="Failure{TError}"/>) that convert implicitly
/// to a matching <see cref="Result{TError}"/> or <see cref="Result{T, TError}"/>.
/// </summary>
/// <remarks>Returning the value or the error itself is shorter and converts implicitly too.</remarks>
public static class Result
{
    /// <summary>Success without a value; converts to any <see cref="Result{TError}"/>.</summary>
    /// <returns>The success marker.</returns>
    public static Success Ok() => default;

    /// <summary>
    /// Success with <paramref name="value"/>; converts to any <see cref="Result{T, TError}"/> with this
    /// <typeparamref name="T"/>. Needed when <typeparamref name="T"/> is an interface: C# ignores user-defined
    /// conversions from interfaces.
    /// </summary>
    /// <typeparam name="T">The value type of the target result.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>The success marker carrying the value.</returns>
    public static Success<T> Ok<T>(T value)
        where T : notnull => new(value);

    /// <summary>
    /// Failure with <paramref name="error"/>; converts to a result with exactly this <typeparamref name="TError"/>.
    /// A union case is not inferred as its union: cast it first (<c>Result.Fail((MyUnion)new MyError())</c>).
    /// </summary>
    /// <typeparam name="TError">The error type of the target result.</typeparam>
    /// <param name="error">The error.</param>
    /// <returns>The failure marker carrying the error.</returns>
    public static Failure<TError> Fail<TError>(TError error)
        where TError : notnull => new(error);
}

/// <summary>Marker for a success without a value, from <see cref="Result.Ok()"/>.</summary>
[MustUse]
public readonly record struct Success;

/// <summary>Marker for a success with a value, from <see cref="Result.Ok{T}(T)"/>.</summary>
/// <typeparam name="T">The value type.</typeparam>
/// <param name="Value">The value.</param>
[MustUse]
public readonly record struct Success<T>(T Value)
    where T : notnull;

/// <summary>Marker for a failure, from <see cref="Result.Fail{TError}(TError)"/>.</summary>
/// <typeparam name="TError">The error type.</typeparam>
/// <param name="Error">The error.</param>
[MustUse]
public readonly record struct Failure<TError>(TError Error)
    where TError : notnull;
