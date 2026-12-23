using System.Text.RegularExpressions;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

// The XML comment generator keeps the source's line breaks: rewrapping a summary would change the document and the
// generated client.
internal sealed partial class DescriptionTransformer : IOpenApiSchemaTransformer, IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken)
    {
        schema.Description = Unwrap(schema.Description);
        return Task.CompletedTask;
    }

    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        operation.Summary = Unwrap(operation.Summary);
        operation.Description = Unwrap(operation.Description);
        foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
            parameter.Description = Unwrap(parameter.Description);

        if (operation.RequestBody is OpenApiRequestBody body)
            body.Description = Unwrap(body.Description);

        foreach (var response in operation.Responses?.Values.OfType<OpenApiResponse>() ?? [])
            response.Description = Unwrap(response.Description);

        return Task.CompletedTask;
    }

    internal static string? Unwrap(string? text) =>
        text is null ? null : LineBreak().Replace(text, " ");

    [GeneratedRegex(@"[ \t]*\r?\n\s*")]
    private static partial Regex LineBreak();
}
