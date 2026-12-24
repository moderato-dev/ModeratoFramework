using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.Modules.AuthorizationServer;

internal static class AccessTokenScheme
{
    private const string Prefix = "Bearer ";

    public static string? TokenIn(HttpRequest request) =>
        request.Headers.Authorization is [{ } header] && header.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
            ? header[Prefix.Length..].Trim()
            : null;

    // The host's own scheme (the session cookie) stays the default, except on an endpoint that says otherwise.
    public static void AddTo(IServiceCollection services)
    {
        string? otherwise = null;
        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, AccessTokenHandler>(
                AuthorizationServerDefaults.AccessTokenScheme,
                _ => { })
            .AddPolicyScheme(
                AuthorizationServerDefaults.SchemeSelector,
                null,
                policy => policy.ForwardDefaultSelector = context =>
                    IsForToken(context) ? AuthorizationServerDefaults.AccessTokenScheme : otherwise);
        services.PostConfigure<AuthenticationOptions>(authentication =>
        {
            otherwise = authentication.DefaultAuthenticateScheme ?? authentication.DefaultScheme;
            authentication.DefaultAuthenticateScheme = AuthorizationServerDefaults.SchemeSelector;
            authentication.DefaultChallengeScheme = AuthorizationServerDefaults.SchemeSelector;
            authentication.DefaultForbidScheme = AuthorizationServerDefaults.SchemeSelector;
        });
    }

    private static bool IsForToken(HttpContext context) =>
        context.GetEndpoint()?.Metadata is { } endpoint
        && (endpoint.GetMetadata<RequiresAccessTokenMetadata>() is not null
            || (endpoint.GetMetadata<AcceptsAccessTokenMetadata>() is not null
                && TokenIn(context.Request) is not null));
}
