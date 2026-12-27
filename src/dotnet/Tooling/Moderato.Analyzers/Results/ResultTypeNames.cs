namespace Moderato.Analyzers.Results;

// The analyzers recognise the types by name and never reference the package.
internal static class ResultTypeNames
{
    public const string Assembly = "Moderato.Results";

    public const string MustUseAttribute = "Moderato.Results.MustUseAttribute";

    public const string ErrorOnlyResult = "Moderato.Results.Result`1";

    public const string ValueResult = "Moderato.Results.Result`2";

    public const string DomainError = "Moderato.Results.DomainError";

    public const string Failure = "Moderato.Results.Failure";

    public static readonly string[] ErrorKinds =
    [
        "Moderato.Results.NotFoundError",
        "Moderato.Results.InvalidReferenceError",
        "Moderato.Results.StateConflictError",
        "Moderato.Results.RuleViolationError",
        "Moderato.Results.InvalidError",
        "Moderato.Results.ConcurrencyError",
    ];

    // A catch-all arm that only calls From(error) hides no error (MOD0103).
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
    public const string Error = "Error";
    public const string FailureProperty = "Failure";
    public const string Match = "Match";
}
