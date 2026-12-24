using Moderato.Results;

namespace Moderato.AspNetCore.Mcp;

/// <summary>What a use case answers, for an AI client.</summary>
public static class McpResultExtensions
{
    /// <summary>Names the argument an error is about; a domain error does not know the arguments of a tool:
    /// <c>.WithArgument(error =&gt; error switch { AccountErrors.InvalidName =&gt; "name", _ =&gt; null })</c>. Only
    /// for a tool: an error leaves it as the answer to the client. Without it a tool simply returns the result.
    /// </summary>
    public static async Task<Result<T, TError>> WithArgument<T, TError>(
        this Task<Result<T, TError>> result,
        Func<TError, string?> argument)
        where T : notnull
        where TError : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(argument);
        var outcome = await result.ConfigureAwait(false);
        return outcome.IsFailure ? throw Failed(outcome.Error, argument) : outcome;
    }

    /// <summary>As <see cref="WithArgument{T, TError}"/>, for a use case without a value.</summary>
    public static async Task<Result<TError>> WithArgument<TError>(
        this Task<Result<TError>> result,
        Func<TError, string?> argument)
        where TError : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(argument);
        var outcome = await result.ConfigureAwait(false);
        return outcome.IsFailure ? throw Failed(outcome.Error, argument) : outcome;
    }

    /// <summary>The value for a resource, which answers with text or bytes and not with a result; an error becomes the
    /// MCP error of the read.</summary>
    /// <returns>The value.</returns>
    public static async Task<T> ToResource<T, TError>(this Task<Result<T, TError>> result)
        where T : notnull
        where TError : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        return (await result.ConfigureAwait(false)).Match(
            success: value => value,
            failure: error => throw UseCaseFailedException.For(error)
        );
    }

    // Thrown, not returned: the error type of the use case has no room for the argument.
    private static UseCaseFailedException Failed<TError>(TError error, Func<TError, string?> argument)
        where TError : notnull =>
        new(new ArgumentError(DomainError.From(error), argument(error)));
}
