using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// ASP.NET Core's XML comment generator parses an <c>&lt;example&gt;</c> as JSON, so <c>17</c> on a string property (an
/// ID as invariant text) becomes the number 17. The example of a string is a string.
/// </summary>
internal sealed class StringExampleSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (schema.Type is not { } type || (type & JsonSchemaType.String) == 0
            || (type & ~(JsonSchemaType.String | JsonSchemaType.Null)) != 0
            || schema.Examples is not { Count: > 0 } examples)
            return Task.CompletedTask;

        for (var i = 0; i < examples.Count; i++)
        {
            if (examples[
                i] is JsonValue value
                    && value.GetValueKind() is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
                examples[i] = JsonValue.Create(value.ToJsonString());
        }

        return Task.CompletedTask;
    }
}
