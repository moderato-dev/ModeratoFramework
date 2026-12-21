using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// A typed ID (property, route or query value) is its primitive, as its JSON converter and <c>IParsable</c> make it.
/// </summary>
internal sealed class IdSchemaTransformer(
    IReadOnlyDictionary<Type, IdSchema> ids
) : IOpenApiSchemaTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken)
    {
        var type = context.JsonTypeInfo.Type;
        var underlying = Nullable.GetUnderlyingType(type);
        if (ids.TryGetValue(underlying ?? type, out var id))
        {
            schema.Type = underlying is null ? id.Type : id.Type | JsonSchemaType.Null;
            schema.Format = id.Format;
            schema.Pattern = null;
            schema.Properties = null;
            schema.Required = null;
            schema.AdditionalProperties = null;
        }

        return Task.CompletedTask;
    }
}
