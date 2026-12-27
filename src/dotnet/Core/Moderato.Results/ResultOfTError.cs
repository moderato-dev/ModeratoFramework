using System.Diagnostics.CodeAnalysis;

namespace Moderato.Results;

/// <summary>The outcome of an operation without a value: success, or its error (one <see cref="DomainError"/> or a
/// <c>union</c> of them). Create it with <see cref="Result.Ok()"/> or implicitly from an error. <c>default</c> is
/// invalid: its members throw.</summary>
/// <typeparam name="TError">The error on failure.</typeparam>
[MustUse]
[SuppressMessage(
    "Usage",
    "CA2225:Operator overloads have named alternates",
    Justification = "Result.Ok and Result.Fail are the named alternates; static members on a generic type would trip "
        + "CA1000.")]
public readonly struct Result<TError> : IEquatable<Result<TError>>
    where TError : notnull
{
    private readonly TError? _error;
    private readonly ResultState _state;

    private Result(TError? error, ResultState state)
    {
        _error = error;
        _state = state;
    }

    /// <summary>Whether the operation succeeded. Throws on <c>default</c>.</summary>
    public bool IsSuccess => State == ResultState.Success;

    /// <summary>Whether the operation failed. Throws on <c>default</c>.</summary>
    public bool IsFailure => State == ResultState.Failure;

    /// <summary>The error. Throws <see cref="InvalidOperationException"/> on a success or <c>default</c>.</summary>
    public TError Error => State == ResultState.Failure ? _error! : throw ResultGuard.NoError(ToString());

    /// <summary>The error, to pass on from a caller whose error type lists it too: <c>return saved.Failure;</c>.
    /// Throws <see cref="InvalidOperationException"/> on a success or <c>default</c>.</summary>
    public Failure Failure => new(DomainError.From(Error));

    private ResultState State => _state != ResultState.Default ? _state : throw ResultGuard.Uninitialized();

    /// <summary>A failure with <paramref name="error"/>. Throws when the error is null or an empty union.</summary>
    /// <param name="error">The error.</param>
    public static implicit operator Result<TError>(TError error) => Failed(error);

    /// <summary>A failure with <paramref name="error"/>, a case of the union <typeparamref name="TError"/>. Throws
    /// <see cref="ArgumentException"/> when the union does not list it; MOD0109 reports that in the build.</summary>
    /// <param name="error">The error.</param>
    public static implicit operator Result<TError>(DomainError error) => Failed(UnionCase<TError>.From(error));

    /// <summary>A failure with the error of another result, from <c>Failure</c>. Throws
    /// <see cref="ArgumentException"/> when <typeparamref name="TError"/> does not list it.</summary>
    /// <param name="failure">The failure of the other result.</param>
    public static implicit operator Result<TError>(Failure failure) => Failed(UnionCase<TError>.From(failure.Error));

    /// <summary>A success, from <see cref="Result.Ok()"/>.</summary>
    /// <param name="success">The success marker.</param>
    public static implicit operator Result<TError>(Success success) => Succeeded();

    /// <summary>A failure with the error of <see cref="Result.Fail{TError}(TError)"/>.</summary>
    /// <param name="failure">The failure marker.</param>
    public static implicit operator Result<TError>(Failure<TError> failure) => Failed(failure.Error);

    /// <summary>Whether both results are equal.</summary>
    /// <param name="left">The first result.</param>
    /// <param name="right">The second result.</param>
    public static bool operator ==(Result<TError> left, Result<TError> right) => left.Equals(right);

    /// <summary>Whether the results differ.</summary>
    /// <param name="left">The first result.</param>
    /// <param name="right">The second result.</param>
    public static bool operator !=(Result<TError> left, Result<TError> right) => !left.Equals(right);

    /// <summary>Runs the function for the branch this result holds.</summary>
    /// <typeparam name="TResult">The outcome of both functions.</typeparam>
    /// <param name="success">Runs on success.</param>
    /// <param name="failure">Runs on failure, with the error (switch over it exhaustively).</param>
    /// <returns>What the chosen function returns.</returns>
    public TResult Match<TResult>(Func<TResult> success, Func<TError, TResult> failure) =>
        IsSuccess ? success() : failure(_error!);

    /// <summary>Transforms the error; a success stays a success and does not run <paramref name="map"/>.</summary>
    /// <typeparam name="TOther">The new error type.</typeparam>
    /// <param name="map">Transforms the error.</param>
    /// <returns>The transformed result.</returns>
    public Result<TOther> MapError<TOther>(Func<TError, TOther> map)
        where TOther : notnull =>
        IsSuccess ? Result<TOther>.Succeeded() : Result<TOther>.Failed(map(_error!));

    /// <inheritdoc />
    public bool Equals(Result<TError> other) =>
        _state == other._state && EqualityComparer<TError?>.Default.Equals(_error, other._error);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is Result<TError> other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(_state, _error);

    /// <summary><c>Ok</c>, <c>Fail(error)</c> (a union shows the case it holds) or <c>default</c>.</summary>
    /// <returns>The description.</returns>
    public override string ToString() => _state switch
    {
        ResultState.Success => "Ok",
        ResultState.Failure => ResultGuard.DescribeFailure(_error),
        _ => "default",
    };

    internal static Result<TError> Succeeded() => new(default, ResultState.Success);

    internal static Result<TError> Failed(TError error) => new(ResultGuard.RequireError(error), ResultState.Failure);
}
