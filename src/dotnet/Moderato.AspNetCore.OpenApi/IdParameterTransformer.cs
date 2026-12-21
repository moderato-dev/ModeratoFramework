using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// ASP.NET Core documents every <c>IParsable</c> route or query value as a plain string; a typed ID there is its
/// primitive, as in the body.
/// </summary>
internal sealed class IdParameterTransformer(
    IReadOnlyDictionary<Type, IdSchema> ids
) : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (operation.Parameters is not { Count: > 0 } parameters)
            return Task.CompletedTask;

        foreach (var description in context.Description.ParameterDescriptions)
        {
            var type = description.Type is null
                ? null
                : Nullable.GetUnderlyingType(description.Type) ?? description.Type;
            if (type is null || !ids.TryGetValue(type, out var id))
                continue;

            var parameter = parameters.OfType<OpenApiParameter>()
                .FirstOrDefault(
                    candidate => string.Equals(candidate.Name, description.Name, StringComparison.OrdinalIgnoreCase));
            if (parameter is null)
                continue;

            var nullable = parameter.Schema?.Type is { } current && (current & JsonSchemaType.Null) != 0;
            parameter.Schema = new OpenApiSchema
            {
                Type = nullable
                ? id.Type | JsonSchemaType.Null
                : id.Type,
                Format = id.Format
            };
        }

        return Task.CompletedTask;
    }
}
