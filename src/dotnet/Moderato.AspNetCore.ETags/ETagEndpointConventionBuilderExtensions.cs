using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.ETags;

/// <summary>
/// Endpoint mapping for versioned resources: GET + HEAD, the documented 304, <c>If-Match</c> on writes.
/// </summary>
public static class ETagEndpointConventionBuilderExtensions
{
    private static readonly string[] GetAndHead = [HttpMethods.Get, HttpMethods.Head];

    /// <summary>Maps <paramref name="handler"/> for <c>GET</c> and <c>HEAD</c> as one endpoint: ASP.NET Core does not
    /// answer <c>HEAD</c> on a <c>MapGet</c> route (405). <see cref="ETagResultExtensions.WithETag"/> drops the body
    /// for <c>HEAD</c>.</summary>
    public static RouteHandlerBuilder MapGetAndHead(
        this IEndpointRouteBuilder endpoints, [StringSyntax("Route")] string pattern, Delegate handler) =>
        endpoints.MapMethods(pattern, GetAndHead, handler);

    /// <summary>
    /// Documents the version <c>ETag</c> and the 304 of <c>If-None-Match</c> (<see cref="ETagMetadata"/>).
    /// </summary>
    /// <param name="builder">The endpoint builder.</param>
    /// <returns>The same builder.</returns>
    public static RouteHandlerBuilder ProducesETag(this RouteHandlerBuilder builder) =>
        builder.WithMetadata(ETagMetadata.Instance).Produces(StatusCodes.Status304NotModified);

    /// <summary>Declares that the items of the list this endpoint returns are edited one by one with <c>If-Match</c>:
    /// the OpenAPI operation gets the extension <c>x-moderato-editable-items</c> and the API conventions require an
    /// integer <c>version</c> in each item (<see cref="EditableItemsMetadata"/>).</summary>
    /// <param name="builder">The endpoint builder.</param>
    /// <returns>The same builder.</returns>
    public static RouteHandlerBuilder ProducesEditableItems(this RouteHandlerBuilder builder) =>
        builder.WithMetadata(EditableItemsMetadata.Instance);

    /// <summary>Requires <c>If-Match</c> with one version <c>ETag</c>: missing 428, anything else 400
    /// (<see cref="ETagProblemCodes"/>). The handler takes an <see cref="IfMatchVersion"/> parameter and maps a stale
    /// version to 412.</summary>
    /// <param name="builder">The endpoint builder.</param>
    public static RouteHandlerBuilder RequireIfMatch(this RouteHandlerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.WithMetadata(IfMatchMetadata.Instance)
            .AddEndpointFilter(static (context, next) => CheckIfMatch(context.HttpContext) is { } problem
                ? ValueTask.FromResult<object?>(problem)
                : next(context));
        return builder
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired);
    }

    private static IResult? CheckIfMatch(HttpContext context)
    {
        var headers = context.Request.Headers.IfMatch;
        if (headers.Count == 0)
        {
            return Problems.Create(StatusCodes.Status428PreconditionRequired, ETagProblemCodes.IfMatchRequired,
                "This change requires If-Match with the ETag of the version it is based on.");
        }

        return headers.Count == 1 && VersionETag.TryParse(headers[0], out _)
            ? null
            : Problems.Create(StatusCodes.Status400BadRequest, ETagProblemCodes.IfMatchInvalid,
                "If-Match must be exactly one ETag as returned by GET.");
    }
}
