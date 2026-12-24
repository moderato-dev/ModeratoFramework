using Microsoft.AspNetCore.Builder;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>Which endpoints a client reaches with an access token.</summary>
public static class AccessTokenEndpointConventionBuilderExtensions
{
    /// <summary>The endpoint takes an access token of this app and nothing else: no session cookie. For both:
    /// <c>AcceptAccessToken()</c>. Every other endpoint refuses an access token.</summary>
    public static TBuilder RequireAccessToken<TBuilder>(this TBuilder endpoint)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        return endpoint.WithMetadata(new AccessTokenMetadata()).RequireAuthorization();
    }
}

internal sealed class AccessTokenMetadata;
