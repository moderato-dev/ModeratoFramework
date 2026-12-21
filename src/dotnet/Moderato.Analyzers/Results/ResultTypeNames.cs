namespace Moderato.Analyzers.Results;

/// <summary>
/// Metadata names of the Moderato.Results types. The analyzers recognise them by name and never reference the package.
/// </summary>
internal static class ResultTypeNames
{
    public const string Assembly = "Moderato.Results";

    /// <summary>Marks types whose values must not be discarded: results and the Ok/Fail markers.</summary>
    public const string MustUseAttribute = "Moderato.Results.MustUseAttribute";

    /// <summary><c>Result&lt;TError&gt;</c>: an operation without a value.</summary>
    public const string ErrorOnlyResult = "Moderato.Results.Result`1";

    /// <summary><c>Result&lt;T, TError&gt;</c>: an operation with a value.</summary>
    public const string ValueResult = "Moderato.Results.Result`2";

    public const string DomainError = "Moderato.Results.DomainError";

    /// <summary>The error kinds: every specific error derives from one (MOD0107).</summary>
    public static readonly string[] ErrorKinds =
    [
        "Moderato.Results.NotFoundError",
        "Moderato.Results.InvalidReferenceError",
        "Moderato.Results.StateConflictError",
        "Moderato.Results.RuleViolationError",
        "Moderato.Results.InvalidError",
        "Moderato.Results.ConcurrencyError",
    ];

    /// <summary>
    /// Types whose <c>From(error)</c> maps every error by its kind; a catch-all arm that only calls it hides no error
    /// (MOD0103).
    /// </summary>
    public static readonly string[] ErrorKindMappers =
    [
        "Moderato.AspNetCore.ProblemDetails.IProblemFactory",
        "Moderato.AspNetCore.ProblemDetails.Problems",
        "Moderato.Messaging.Abstractions.MessageOutcome",
    ];

    public const string ErrorKindMapperMethod = "From";

    public const string IsSuccess = "IsSuccess";
    public const string IsFailure = "IsFailure";
    public const string Value = "Value";
    public const string Match = "Match";
}
