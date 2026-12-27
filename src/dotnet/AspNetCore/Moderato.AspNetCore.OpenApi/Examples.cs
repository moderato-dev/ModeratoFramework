using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

internal static class Examples
{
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
