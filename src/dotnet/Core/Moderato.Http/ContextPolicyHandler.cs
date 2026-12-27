using Microsoft.Extensions.Options;
using Moderato.Context;

namespace Moderato.Http;

// Context headers and baggage leave the process only for a client marked internal, whoever added them.
internal sealed class ContextPolicyHandler(
    string clientName,
    IOptionsMonitor<ModeratoHttpClientOptions> options
) : DelegatingHandler
{
    private static readonly string[] Internal =
    [
        ContextHeaders.UserId, ContextHeaders.SystemActor, ContextHeaders.TriggeredByUserId, ContextHeaders.TenantId,
        ContextHeaders.UnitId,
        ContextHeaders.AuditScopeId, ContextHeaders.AuditScopeKey,
        ContextHeaders.AuditScopeCategory, ContextHeaders.AuditScopeParameters, ContextHeaders.AuditScopeExtensions,
        ContextHeaders.OriginApplication, ContextHeaders.OriginChannel,
        ContextHeaders.OriginSessionId, ContextHeaders.OriginUnitId, ContextHeaders.OriginActingForUserId,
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
