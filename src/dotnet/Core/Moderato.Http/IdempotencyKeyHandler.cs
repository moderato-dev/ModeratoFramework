using Microsoft.Extensions.Options;

namespace Moderato.Http;

// Outside the resilience pipeline: every retry repeats the same key.
internal sealed class IdempotencyKeyHandler(
    string clientName,
    IOptionsMonitor<ModeratoHttpClientOptions> options
) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var isUnsafe = request.Method == HttpMethod.Post || request.Method == HttpMethod.Patch;
        if (isUnsafe && options.Get(clientName).IsIdempotencyKeyAdded && !request.Headers.Contains(
            HttpRequestMessageExtensions.IdempotencyKeyHeader))
            request.WithIdempotencyKey();
        return base.SendAsync(request, cancellationToken);
    }
}
