using Moderato.Context;

namespace Moderato.Http;

/// <summary>Helpers for outbound requests.</summary>
public static class HttpRequestMessageExtensions
{
    /// <summary>The header a receiver uses to deduplicate a repeated request.</summary>
    public const string IdempotencyKeyHeader = "Idempotency-Key";

    /// <summary>Marks a non-idempotent call (POST, PATCH) as safe to repeat: the resilience pipeline then retries it,
    /// all attempts with this key. Only for receivers that honour the key. Pass a stable key (an ID of your own
    /// operation) when the caller may retry too. Sent as a quoted string (RFC 9651), as the IETF draft asks.</summary>
    /// <param name="request">The request.</param>
    /// <param name="key">The key, 1 to 255 visible ASCII characters; a new GUID when omitted.</param>
    public static HttpRequestMessage WithIdempotencyKey(this HttpRequestMessage request, string? key = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        key ??= Guid.NewGuid().ToString("D");
        if (key.Length is 0 or > 255 || key.Any(character => character is < '!' or > '~'))
            throw new ArgumentException("An idempotency key is 1 to 255 visible ASCII characters.", nameof(key));

        request.Headers.Remove(IdempotencyKeyHeader);
        var escaped = key.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);
        request.Headers.TryAddWithoutValidation(IdempotencyKeyHeader, $"\"{escaped}\"");
        return request;
    }

    /// <summary>Adds the captured context (user, tenant, audit scope, culture) for an INTERNAL service. Call it in the
    /// caller's scope. Removed again unless the client has
    /// <see cref="ModeratoHttpClientOptions.IsContextPropagated"/>.</summary>
    /// <param name="request">The request.</param>
    /// <param name="propagator">The scoped propagator of the calling scope.</param>
    public static HttpRequestMessage WithContext(this HttpRequestMessage request, IContextPropagator propagator)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(propagator);
        foreach (var (name, value) in propagator.Capture())
        {
            if (name is ContextHeaders.TraceParent or ContextHeaders.TraceState)
                continue;

            request.Headers.Remove(name);
            request.Headers.TryAddWithoutValidation(name, value);
        }

        return request;
    }

    /// <summary>
    /// Whether the request may be sent again without a second effect: an idempotent method or an
    /// <c>Idempotency-Key</c>.
    /// </summary>
    public static bool IsRepeatable(this HttpRequestMessage request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return IsIdempotentMethod(request.Method) || request.Headers.Contains(IdempotencyKeyHeader);
    }

    private static bool IsIdempotentMethod(HttpMethod method) =>
        method == HttpMethod.Get || method == HttpMethod.Head || method == HttpMethod.Put
        || method == HttpMethod.Delete || method == HttpMethod.Options;
}
