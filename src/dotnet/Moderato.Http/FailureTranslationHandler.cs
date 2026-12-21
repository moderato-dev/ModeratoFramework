using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Moderato.Http;

/// <summary>
/// Outermost handler: the resilience library's exceptions never reach an adapter (no Polly types in the public API).
/// </summary>
internal sealed class FailureTranslationHandler(
    string clientName
) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await base.SendAsync(request, cancellationToken);
        }
        catch (BrokenCircuitException exception)
        {
            throw new OutboundCircuitOpenException(clientName, exception);
        }
        catch (TimeoutRejectedException exception)
        {
            throw new TimeoutException($"The call of outbound client '{clientName}' timed out.", exception);
        }
    }
}
