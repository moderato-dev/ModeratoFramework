using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Localization;
using Moderato.Localization;
using Moderato.Results;

namespace Moderato.AspNetCore.Mcp;

// One thing that is wrong with a call: where, which rule, and what to do about it.
internal sealed record Problem(
    string? Field,
    string Code,
    string Rule,
    IReadOnlyDictionary<string, object?>? Parameters,
    string Solution
);

internal sealed class ProblemText(
    DomainErrorLocalizer errors,
    IStringLocalizerFactory localizers
)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Read by an AI, not by a browser: é instead of \u00e9.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly IStringLocalizer _localizer = localizers.Create(typeof(ProblemText));

    public Problem Of(ArgumentError failure) => Of(failure.Error, failure.Argument, SolutionOf(failure.Error));

    // An argument that is not valid: always for the caller to correct.
    public Problem OfArgument(DomainError error, string field) => Of(error, field, McpProblemCodes.CorrectValue);

    public Problem OfCode(
        string code,
        string? field,
        string solution,
        IReadOnlyDictionary<string, object?>? parameters = null) =>
        new(field, code, Translate(code, parameters), null, Translate(solution, parameters));

    public Problem OfRule(string rule, string field) =>
        new(field, McpProblemCodes.ValueInvalid, rule, null, _localizer[McpProblemCodes.CorrectValue]);

    public static string ToJson(IReadOnlyList<Problem> problems) =>
        JsonSerializer.Serialize(new { errors = problems }, Json);

    private Problem Of(DomainError error, string? field, string solution)
    {
        var localized = errors.Localize(error);
        return new Problem(
            field,
            localized.Code,
            localized.Detail,
            localized.Parameters.Count > 0 ? localized.Parameters : null,
            _localizer[solution]);
    }

    private string Translate(string key, IReadOnlyDictionary<string, object?>? parameters) =>
        parameters is null ? _localizer[key] : _localizer[key, parameters];

    private static string SolutionOf(DomainError error) => error switch
    {
        NotFoundError => McpProblemCodes.FindIt,
        InvalidReferenceError => McpProblemCodes.CorrectReference,
        StateConflictError => McpProblemCodes.ReadState,
        RuleViolationError => McpProblemCodes.FollowRule,
        ConcurrencyError => McpProblemCodes.ReadAgain,
        _ => McpProblemCodes.CorrectValue,
    };
}
