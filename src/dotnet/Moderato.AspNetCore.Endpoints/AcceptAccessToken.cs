using Microsoft.AspNetCore.Builder;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Endpoints that other programs may call, next to the app's own pages.</summary>
public static class AcceptAccessTokenEndpointConventionBuilderExtensions
{
    /// <summary>The endpoint takes the session of a signed-in user or an access token of the app's authorization server
    /// (<c>AddAuthorizationServerModule</c>); without that module only the session. Say it per endpoint: every other
    /// endpoint refuses an access token.</summary>
    public static TBuilder AcceptAccessToken<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.WithMetadata(AcceptsAccessTokenMetadata.Instance);
    }
}

/// <summary>Endpoint metadata of
/// <see cref="AcceptAccessTokenEndpointConventionBuilderExtensions.AcceptAccessToken{TBuilder}"/>.</summary>
public sealed class AcceptsAccessTokenMetadata
{
    private AcceptsAccessTokenMetadata()
    {
    }

    /// <summary>The one instance.</summary>
    public static AcceptsAccessTokenMetadata Instance { get; } = new();
}
