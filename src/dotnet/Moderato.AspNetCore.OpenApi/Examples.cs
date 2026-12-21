using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// Whether a schema has an example (<see cref="Has"/>), for the example convention test.
/// </summary>
internal static class Examples
{
    /// <summary>
    /// An example of its own, or a component whose properties carry them: a reference, a composition with one, or a
    /// list or map of one.
    /// </summary>
    public static bool Has(IOpenApiSchema? schema) => schema switch
    {
        null => false,
        OpenApiSchemaReference => true,
        _ => schema.Examples is { Count: > 0 }
            || (schema.AllOf ?? []).Concat(schema.OneOf ?? []).Concat(schema.AnyOf ?? []).Any(
                part => part is OpenApiSchemaReference)
            || schema.Items is OpenApiSchemaReference
            || schema.AdditionalProperties is OpenApiSchemaReference,
    };
}
