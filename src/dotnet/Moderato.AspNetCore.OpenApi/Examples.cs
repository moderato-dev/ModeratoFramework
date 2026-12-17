using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// Turns an XML <c>&lt;example&gt;</c> into JSON of the schema's type: <c>null</c> is JSON null (for any type), text for strings,
/// parsed JSON otherwise.
/// </summary>
internal static class Examples
{
    /// <summary>Whether there is an example; <paramref name="value"/> is <see langword="null"/> for the JSON null example.</summary>
    public static bool TryParse(string? example, IOpenApiSchema? schema, out JsonNode? value)
    {
        value = null;
        if (example is null)
            return false;
        if (example.Trim() == "null")
            return true;

        var type = schema?.Type ?? 0;
        if ((type & JsonSchemaType.String) != 0)
        {
            value = JsonValue.Create(example);
            return true;
        }

        try
        {
            value = JsonNode.Parse(example) ?? JsonValue.Create(example);
        }
        catch (JsonException)
        {
            value = JsonValue.Create(example);
        }

        return true;
    }

    /// <summary>
    /// An example of its own, or a component whose properties carry them: a reference, a composition with one, or a list or
    /// map of one.
    /// </summary>
    public static bool Has(IOpenApiSchema? schema) => schema switch
    {
        null => false,
        OpenApiSchemaReference => true,
        _ => schema.Examples is { Count: > 0 }
            || (schema.AllOf ?? []).Concat(schema.OneOf ?? []).Concat(schema.AnyOf ?? []).Any(part => part is OpenApiSchemaReference)
            || schema.Items is OpenApiSchemaReference
            || schema.AdditionalProperties is OpenApiSchemaReference,
    };
}
