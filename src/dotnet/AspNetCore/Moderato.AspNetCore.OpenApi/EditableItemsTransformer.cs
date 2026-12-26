using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.OpenApi;

internal sealed class EditableItemsTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (!context.Description.ActionDescriptor.EndpointMetadata.OfType<EditableItemsMetadata>().Any())
            return Task.CompletedTask;

        operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        operation.Extensions[EditableItemsMetadata.ExtensionName] = new JsonNodeExtension(JsonValue.Create(true));

        return Task.CompletedTask;
    }
}
