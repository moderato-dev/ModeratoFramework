using Microsoft.Extensions.Options;
using Moderato.Context;

namespace Moderato.Http;

/// <summary>
/// Enforces what leaves the process: unless the client is marked internal
/// (<see cref="ModeratoHttpClientOptions.IsContextPropagated"/>), context headers (user, tenant, audit scope, culture)
/// and baggage are removed, whoever added them.
/// </summary>
internal sealed class ContextPolicyHandler(
    string clientName,
    IOptionsMonitor<ModeratoHttpClientOptions> options
) : DelegatingHandler
{
    private static readonly string[] Internal =
    [
        ContextHeaders.UserId, ContextHeaders.TenantId, ContextHeaders.AuditScopeId, ContextHeaders.AuditScopeKey,
        ContextHeaders.Culture, ContextHeaders.UICulture, "baggage",
    ];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (!options.Get(clientName).IsContextPropagated)
        {
            foreach (var header in Internal)
                request.Headers.Remove(header);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
