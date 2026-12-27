using System.Text.Json.Serialization;
using Moderato.Localization;

namespace Moderato.AspNetCore.ProblemDetails;

// One entry of ProblemMembers.FieldErrors; no messageKey for a text without a key (a custom ErrorMessage).
internal sealed record FieldError(
    [property: JsonPropertyName("field")] string Field,
    [property: JsonPropertyName("messageKey")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? MessageKey,
    [property: JsonPropertyName("parameters")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, object?>? Parameters,
    [property: JsonPropertyName("detail")] string Detail
)
{
    public static FieldError[] Of(IEnumerable<string> fields, LocalizedDomainError localized) =>
        [.. fields.Select(
            field => new FieldError(field, localized.MessageKey, localized.Parameters, localized.Detail))];
}
