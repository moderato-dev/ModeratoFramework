using System.Globalization;
using System.Runtime.CompilerServices;

namespace Moderato.Results;

/// <summary><see cref="Default"/> is what <c>default(Result…)</c> holds: neither success nor failure.</summary>
internal enum ResultState : byte
{
    Default,
    Success,
    Failure,
}

internal static class ResultGuard
{
    public static TError RequireError<TError>(TError error)
    {
        if (error is null)
            throw new ArgumentNullException(nameof(error), "A failed result needs an error.");

        if (error is IUnion { Value: null })
            throw new ArgumentException(
                $"default({typeof(TError).Name}) holds no case and cannot be the error of a result.", nameof(error));

        return error;
    }

    public static InvalidOperationException Uninitialized() =>
        new("The result is default: neither success nor failure. Return a value, an error, Result.Ok or Result.Fail.");

    public static InvalidOperationException NoValue(string description) =>
        new($"The result has no value: it is {description}. Check IsFailure first.");

    public static InvalidOperationException NoError(string description) =>
        new($"The result has no error: it is {description}. Check IsFailure first.");

    /// <summary>Describes the error, unwrapping a union to the case it holds.</summary>
    public static string DescribeFailure<TError>(TError error) =>
        string.Create(CultureInfo.InvariantCulture, $"Fail({(error is IUnion union ? union.Value : error)})");
}
