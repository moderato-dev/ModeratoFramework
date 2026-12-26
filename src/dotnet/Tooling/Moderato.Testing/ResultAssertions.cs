using Moderato.Results;
using Xunit;
using Xunit.Sdk;

namespace Moderato.Testing;

/// <summary>Assertions on <see cref="Result{T, TError}"/> and <see cref="Result{TError}"/> that return what they
/// unwrapped: <c>var error = result.AssertFailure().Is&lt;AccountErrors.MaxReached&gt;();</c></summary>
public static class ResultAssertions
{
    /// <summary>Asserts that the result is a success and returns its value; the failure message shows the actual
    /// error.</summary>
    /// <returns>The value.</returns>
    public static T AssertSuccess<T, TError>(this Result<T, TError> result)
        where T : notnull
        where TError : notnull =>
        result.IsSuccess
            ? result.Value
            : throw Fail($"Expected a success, but the result failed with {DomainError.From(result.Error)}.");

    /// <summary>Asserts that the result is a success; the failure message shows the actual error.</summary>
    /// <typeparam name="TError">The error type.</typeparam>
    /// <param name="result">The result under test.</param>
    public static void AssertSuccess<TError>(this Result<TError> result)
        where TError : notnull
    {
        if (result.IsFailure)
            throw Fail($"Expected a success, but the result failed with {DomainError.From(result.Error)}.");
    }

    /// <summary>Asserts that the result is a failure; continue with <see cref="FailureAssertion.Is{TCase}"/> to name
    /// the expected error.</summary>
    /// <returns>The failure, whatever case it holds.</returns>
    public static FailureAssertion AssertFailure<T, TError>(this Result<T, TError> result)
        where T : notnull
        where TError : notnull =>
        result.IsFailure
            ? new FailureAssertion(DomainError.From(result.Error))
            : throw Fail($"Expected a failure, but the result succeeded with {result}.");

    /// <summary>Asserts that the result is a failure; continue with <see cref="FailureAssertion.Is{TCase}"/> to name
    /// the expected error.</summary>
    /// <typeparam name="TError">The error type: a domain error or a union of them.</typeparam>
    /// <param name="result">The result under test.</param>
    /// <returns>The failure, whatever case it holds.</returns>
    public static FailureAssertion AssertFailure<TError>(this Result<TError> result)
        where TError : notnull =>
        result.IsFailure
            ? new FailureAssertion(DomainError.From(result.Error))
            : throw Fail("Expected a failure, but the result succeeded.");

    internal static XunitException Fail(string message)
    {
        try
        {
            Assert.Fail(message);
        }
        catch (XunitException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("Assert.Fail returned.");
    }
}
