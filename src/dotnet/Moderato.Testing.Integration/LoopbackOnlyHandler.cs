namespace Moderato.Testing.Integration;

/// <summary>
/// Wraps the network handler of every <see cref="IHttpClientFactory"/> client in the app under test: calls to loopback
/// addresses (a local stub server) go through; any other host is refused at once. A real call from a test would fail
/// transiently, and the client's retry backoff runs on the fake clock nobody advances: the test would hang instead of
/// failing.
/// </summary>
internal sealed class LoopbackOnlyHandler(
    string clientName,
    HttpMessageHandler network
) : DelegatingHandler(network)
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.RequestUri is { IsAbsoluteUri: true, IsLoopback: true })
            return base.SendAsync(request, cancellationToken);

        var target = request.RequestUri is { IsAbsoluteUri: true } uri
            ? uri.GetLeftPart(UriPartial.Authority)
            : request.RequestUri?.ToString();
        throw new InvalidOperationException(
            $"Outbound HTTP client '{clientName}' called {target} from an integration test. Tests do not reach real "
            + "services: "
            + "stub the client in the fixture (ConfigureServices(s => "
                + $"s.AddHttpClient(\"{clientName}\").ConfigurePrimaryHttpMessageHandler(...))) "
            + "or replace the port it implements (ReplaceService). Every fixture that hosts the app needs the stub, "
                + "not only the module's own.");
    }
}
