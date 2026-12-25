using System.Net.Http.Headers;
using System.Text.Json;
using Xunit;

namespace Moderato.Testing.Integration;

/// <summary>
/// Request helpers for the HTTP conventions: conditional requests, <c>Idempotency-Key</c>, <c>QUERY</c>.
/// </summary>
public static class HttpRequestExtensions
{
    /// <summary>The header that makes a create request idempotent.</summary>
    public const string IdempotencyKeyHeader = "Idempotency-Key";

    /// <summary>Sends <c>If-Match</c>: the update succeeds only on this version (else 412; missing 428).</summary>
    /// <param name="request">The request.</param>
    /// <param name="etag">The <c>ETag</c> the client read.</param>
    /// <returns>The request.</returns>
    public static HttpRequestMessage WithIfMatch(this HttpRequestMessage request, EntityTagHeaderValue etag)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.IfMatch.Add(etag);
        return request;
    }

    /// <summary>Sends <c>If-None-Match</c>: 304 while the resource still has this version.</summary>
    /// <param name="request">The request.</param>
    /// <param name="etag">The <c>ETag</c> the client read.</param>
    /// <returns>The request.</returns>
    public static HttpRequestMessage WithIfNoneMatch(this HttpRequestMessage request, EntityTagHeaderValue etag)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.IfNoneMatch.Add(etag);
        return request;
    }

    /// <summary>Sends <c>Idempotency-Key</c>: the same key twice gives the same response and one effect.</summary>
    /// <param name="request">The request.</param>
    /// <param name="key">The key without quotes; reuse it to repeat the request.</param>
    /// <returns>The request.</returns>
    public static HttpRequestMessage WithIdempotencyKey(this HttpRequestMessage request, string key)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(key);
        var escaped = key.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);
        request.Headers.Add(IdempotencyKeyHeader, $"\"{escaped}\"");
        return request;
    }

    /// <summary>Sends a request to a route of the app, cancelled with the test. The body is sent as JSON, an
    /// <see cref="HttpContent"/> as it is:
    /// <c>client.SendAsync(HttpMethod.Put, "/items/1", body, request => request.WithIfMatch(etag))</c>.</summary>
    /// <returns>The response; dispose it.</returns>
    public static async Task<HttpResponseMessage> SendAsync(
        this HttpClient client,
        HttpMethod method,
        string route,
        object? body = null,
        Action<HttpRequestMessage>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(route);

        // A Location header can be absolute; on Linux "/items" would parse as an absolute file path.
        var kind = route.StartsWith('/', StringComparison.Ordinal) ? UriKind.Relative : UriKind.RelativeOrAbsolute;
        using var request = new HttpRequestMessage(method, new Uri(route, kind))
        {
            Content = body switch
            {
                null => null,
                HttpContent content => content,
                _ => JsonContent.Create(body, body.GetType(), options: JsonSerializerOptions.Web),
            },
        };
        configure?.Invoke(request);
        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    /// <summary>Sends an HTTP <c>QUERY</c> with a JSON body: the convention for complex searches instead of <c>POST
    /// /search</c>.</summary>
    /// <returns>The response; dispose it.</returns>
    public static async Task<HttpResponseMessage> QueryAsJsonAsync<TValue>(
        this HttpClient client, Uri requestUri, TValue value, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        using var request = new HttpRequestMessage(HttpMethod.Query, requestUri)
        {
            Content = JsonContent.Create(value, options: JsonSerializerOptions.Web),
        };
        return await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
