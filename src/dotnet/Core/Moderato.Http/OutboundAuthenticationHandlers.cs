using System.Net.Http.Headers;

namespace Moderato.Http;

internal sealed class TokenAuthenticationHandler(
    string clientName,
    IOutboundTokenProvider provider
) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var token = await provider.GetTokenAsync(clientName, cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue(token.Scheme, token.Value);
        return await base.SendAsync(request, cancellationToken);
    }
}

internal sealed class ApiKeyAuthenticationHandler(
    string headerName,
    Func<string> apiKey
) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        request.Headers.Remove(headerName);
        request.Headers.TryAddWithoutValidation(headerName, apiKey());
        return base.SendAsync(request, cancellationToken);
    }
}
