using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// Headers other packages attach as endpoint metadata: each <see cref="IRequestHeaderMetadata"/> becomes a header
/// parameter (once per name), each <see cref="IResponseHeaderMetadata"/> a header of the responses it names (none: 2xx
/// and 304).
/// </summary>
internal sealed class HeaderTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        foreach (var header in metadata.OfType<IRequestHeaderMetadata>())
            AddParameter(operation, header);

        foreach (var header in metadata.OfType<IResponseHeaderMetadata>())
            AddResponseHeader(operation, header);

        return Task.CompletedTask;
    }

    private static void AddParameter(OpenApiOperation operation, IRequestHeaderMetadata header)
    {
        var parameters = operation.Parameters ??= [];
        if (parameters.Any(
            parameter => parameter.In == ParameterLocation.Header && string.Equals(
                parameter.Name,
                header.HeaderName,
                StringComparison.OrdinalIgnoreCase)))
            return;

        parameters.Add(new OpenApiParameter
        {
            Name = header.HeaderName,
            In = ParameterLocation.Header,
            Required = header.IsRequired,
            Description = header.Description,
            Schema = new OpenApiSchema { Type = JsonSchemaType.String },
        });
    }

    private static void AddResponseHeader(OpenApiOperation operation, IResponseHeaderMetadata header)
    {
        foreach (var (status, response) in operation.Responses ?? [])
        {
            if (response is not OpenApiResponse concrete || !Carries(header, status))
                continue;

            concrete.Headers ??= new Dictionary<string, IOpenApiHeader>(StringComparer.OrdinalIgnoreCase);
            concrete.Headers.TryAdd(header.HeaderName, new OpenApiHeader
            {
                Description = header.Description,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            });
        }
    }

    private static bool Carries(IResponseHeaderMetadata header, string status) =>
        int.TryParse(
            status,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var code) && (header.StatusCodes.Count > 0
            ? header.StatusCodes.Contains(code)
            : code is (>= 200 and < 300) or StatusCodes.Status304NotModified);
}
