using System.Diagnostics.CodeAnalysis;

namespace Moderato.Mail.Templates;

/// <summary>A mail text that parses, but cannot be written with the data of the mail.</summary>
[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "Always carries the problem; only this package creates it.")]
public sealed class MailTextException : Exception
{
    internal MailTextException(MailTextProblem problem, Exception innerException)
        : base($"A mail text cannot be written: {problem.Kind} {problem.Name}".TrimEnd(), innerException) =>
        Problem = problem;

    /// <summary>What is wrong, for the field of an editor.</summary>
    public MailTextProblem Problem { get; }
}
