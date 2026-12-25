using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Moderato.AspNetCore.ETags;

/// <summary>Adds the version <c>ETag</c> to a result: <c>Results.Ok(ok).WithETag(ok.Version, context)</c>.</summary>
public static class ETagResultExtensions
{
    /// <summary>Sets <c>ETag</c> to the version (<see cref="VersionETag"/>). On <c>GET</c>/<c>HEAD</c> with a matching
    /// <c>If-None-Match</c> the result becomes 304 without a body; on <c>HEAD</c> the result's headers are sent without
    /// its body. Other methods (a <c>PUT</c> answering the new version) only get the header.</summary>
    /// <returns>The result to return from the endpoint.</returns>
    public static IResult WithETag(this IResult result, long version, HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(context);

        var etag = VersionETag.From(version);
        context.Response.Headers.ETag = etag.ToString();

        var method = context.Request.Method;
        var isHead = HttpMethods.IsHead(method);
        if ((isHead || HttpMethods.IsGet(method)) && VersionETag.IsMatchedBy(context.Request.Headers.IfNoneMatch, etag))
        {
            return TypedResults.StatusCode(StatusCodes.Status304NotModified);
        }

        return isHead ? new HeadersOnlyResult(result) : result;
    }

    // HEAD without a body on any server, not only those that drop it themselves.
    private sealed class HeadersOnlyResult(
        IResult inner
    ) : IResult, INestedHttpResult
    {
        public IResult Result => inner;

        public async Task ExecuteAsync(HttpContext httpContext)
        {
            var body = httpContext.Features.GetRequiredFeature<IHttpResponseBodyFeature>();
            var discard = new StreamResponseBodyFeature(Stream.Null, body);
            httpContext.Features.Set<IHttpResponseBodyFeature>(discard);
            try
            {
                await inner.ExecuteAsync(httpContext);
                await discard.CompleteAsync();
            }
            finally
            {
                httpContext.Features.Set(body);
            }
        }
    }
}
