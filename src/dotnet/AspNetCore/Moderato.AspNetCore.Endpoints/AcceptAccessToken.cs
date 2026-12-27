using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Moderato.Authorization;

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
        return builder.WithMetadata(AcceptsAccessTokenMetadata.Instance).LeavesOutOnlyInApp();
    }

    /// <summary>The endpoint takes an access token of the app's authorization server
    /// (<c>AddAuthorizationServerModule</c>) and nothing else: no session cookie. Without that module: whoever the
    /// app's own scheme signs in. Every other endpoint refuses an access token.</summary>
    public static TBuilder RequireAccessToken<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.WithMetadata(RequiresAccessTokenMetadata.Instance).RequireAuthorization().LeavesOutOnlyInApp();
    }

    // The handler is a parameter of the endpoint, so the mark on the use case is enough.
    private static TBuilder LeavesOutOnlyInApp<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.Add(endpoint =>
        {
            var handler = endpoint.Metadata.OfType<MethodInfo>()
                .SelectMany(method => method.GetParameters())
                .Select(parameter => parameter.ParameterType)
                .FirstOrDefault(type => type.IsDefined(typeof(OnlyInAppAttribute), inherit: false));
            if (handler is not null)
            {
                throw new InvalidOperationException(
                    $"'{endpoint.DisplayName}' takes access tokens, but {handler.Name} is [OnlyInApp]: only the "
                    + "session of a signed-in user reaches it. Remove AcceptAccessToken() or RequireAccessToken().");
            }
        });
        return builder;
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
