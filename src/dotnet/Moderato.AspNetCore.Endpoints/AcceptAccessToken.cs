using Microsoft.AspNetCore.Builder;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Endpoints that other programs may call with an access token of the app.</summary>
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

    /// <summary>The endpoint takes an access token of the app's authorization server
    /// (<c>AddAuthorizationServerModule</c>) and nothing else: no session cookie. Without that module: whoever the
    /// app's own scheme signs in. Every other endpoint refuses an access token.</summary>
    public static TBuilder RequireAccessToken<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.WithMetadata(RequiresAccessTokenMetadata.Instance).RequireAuthorization();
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

/// <summary>Endpoint metadata of
/// <see cref="AcceptAccessTokenEndpointConventionBuilderExtensions.RequireAccessToken{TBuilder}"/>.</summary>
public sealed class RequiresAccessTokenMetadata
{
    private RequiresAccessTokenMetadata()
    {
    }

    /// <summary>The one instance.</summary>
    public static RequiresAccessTokenMetadata Instance { get; } = new();
}
