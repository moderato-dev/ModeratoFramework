using System.Text.RegularExpressions;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// ASP.NET Core's XML comment generator keeps the line breaks (and indentation) of the source comment, so rewrapping a
/// summary would change the document and the client generated from it. A line break and the white space around it
/// become one space: what CommonMark renders for a single line break. A <c>&lt;para&gt;</c> arrives as a single line
/// break too, so it continues the text.
/// </summary>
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
