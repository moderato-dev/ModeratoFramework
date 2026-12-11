using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>Turns an XML <c>&lt;example&gt;</c> into JSON of the schema's type: text for strings, parsed JSON otherwise.</summary>
internal static class Examples
{
    public static JsonNode? Parse(string? example, IOpenApiSchema? schema)
    {
        if (example is null)
            return null;

        var type = schema?.Type ?? 0;
        if ((type & JsonSchemaType.String) != 0)
            return JsonValue.Create(example);

        try
        {
            return JsonNode.Parse(example) ?? JsonValue.Create(example);
        }
        catch (JsonException)
        {
            return JsonValue.Create(example);
        }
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
