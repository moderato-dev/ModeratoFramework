using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// One endpoint for GET and HEAD (<c>MapGetAndHead</c>) has one name, so both operations would get the same
/// <c>operationId</c>, which client generators refuse. The HEAD operation gets <c>Head</c> + the name without a leading
/// <c>Get</c>: <c>GetSeat</c> → <c>HeadSeat</c>, <c>Seat</c> → <c>HeadSeat</c>.
/// </summary>
internal sealed class HeadOperationIdTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (operation.OperationId is not { Length: > 0 } id
            || !HttpMethods.IsHead(context.Description.HttpMethod ?? string.Empty)
            || !context.Description.ActionDescriptor.EndpointMetadata.OfType<IHttpMethodMetadata>().Any(
                methods => methods.HttpMethods.Any(HttpMethods.IsGet)))
        {
            return Task.CompletedTask;
        }

        operation.OperationId = "Head" + (id.StartsWith("Get", StringComparison.Ordinal) && id.Length > 3
            ? id[3..]
            : id);
        return Task.CompletedTask;
    }
}
