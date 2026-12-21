using System.Net.Http.Headers;
using System.Text.Json;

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
    /// <param name="key">The key; reuse it to repeat the request.</param>
    /// <returns>The request.</returns>
    public static HttpRequestMessage WithIdempotencyKey(this HttpRequestMessage request, string key)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.Add(IdempotencyKeyHeader, key);
        return request;
    }

    /// <summary>
    /// Sends an HTTP <c>QUERY</c> with a JSON body: the convention for complex searches instead of <c>POST /search</c>.
    /// </summary>
    /// <typeparam name="TValue">The query type.</typeparam>
    /// <param name="client">The client.</param>
    /// <param name="requestUri">The endpoint.</param>
    /// <param name="value">The query, serialized with the web defaults (camelCase).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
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
