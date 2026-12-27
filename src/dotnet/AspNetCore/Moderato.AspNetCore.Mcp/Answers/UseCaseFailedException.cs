using System.Diagnostics.CodeAnalysis;
using Moderato.Results;

namespace Moderato.AspNetCore.Mcp;

// The SDK turns what a method returns into JSON itself, without a hook for errors: an error leaves that step as an
// exception, and AnswerErrors makes it the answer.
[SuppressMessage("Design", "CA1032", Justification = "Always carries the error; never leaves this package.")]
[SuppressMessage("Design", "CA1064", Justification = "Never leaves this package.")]
internal sealed class UseCaseFailedException(
    ArgumentError failure
) : Exception(failure.Error.Code)
{
    public ArgumentError Failure { get; } = failure;

    public static UseCaseFailedException For<TError>(TError error)
        where TError : notnull =>
        new(new ArgumentError(DomainError.From(error), Argument: null));
}
