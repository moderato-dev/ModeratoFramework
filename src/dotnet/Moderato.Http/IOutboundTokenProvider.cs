namespace Moderato.Http;

/// <summary>
/// Supplies the token of OUR application (client credentials, managed identity, token exchange) for a client's outbound
/// calls. Implementations cache; the handler asks on every attempt. A provider never returns the token of the incoming
/// request (ADR: never forward our own token); to act for the user, exchange it (on-behalf-of) in the app.
/// </summary>
public interface IOutboundTokenProvider
{
    /// <summary>Returns the token for the client named <paramref name="clientName"/>.</summary>
    ValueTask<OutboundToken> GetTokenAsync(string clientName, CancellationToken cancellationToken);
}
