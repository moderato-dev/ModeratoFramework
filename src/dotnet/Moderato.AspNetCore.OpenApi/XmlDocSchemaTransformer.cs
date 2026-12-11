using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// <c>&lt;summary&gt;</c> → description of a contract type or property; <c>&lt;example&gt;</c> → example of a property.
/// A property of an object type points to that type's component: it gets neither (they would land on the shared component).
/// </summary>
internal sealed class XmlDocSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.JsonPropertyInfo is null)
        {
            if (context.JsonTypeInfo.Kind == JsonTypeInfoKind.Object && XmlDocs.Of(context.JsonTypeInfo.Type) is { Summary: { } summary })
                schema.Description ??= summary;
            return Task.CompletedTask;
        }

        if (context.JsonTypeInfo.Kind == JsonTypeInfoKind.Object || context.JsonPropertyInfo.AttributeProvider is not MemberInfo member || XmlDocs.Of(member) is not { } doc)
            return Task.CompletedTask;

        schema.Description ??= doc.Summary;
        if (schema.Examples is not { Count: > 0 } && Examples.TryParse(doc.Example, schema, out var example))
            schema.Examples = [example!];   // a null element is the JSON null example
        return Task.CompletedTask;
    }
}
