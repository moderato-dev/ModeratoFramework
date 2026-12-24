using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.AuthorizationServer;

internal static class AccessTokenScheme
{
    // The host's own scheme (the session cookie) stays the default, except on an endpoint with RequireAccessToken().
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
                    context.GetEndpoint()?.Metadata.GetMetadata<AccessTokenMetadata>() is null
                        ? otherwise
                        : AuthorizationServerDefaults.AccessTokenScheme);
        services.PostConfigure<AuthenticationOptions>(authentication =>
        {
            otherwise = authentication.DefaultAuthenticateScheme ?? authentication.DefaultScheme;
            authentication.DefaultAuthenticateScheme = AuthorizationServerDefaults.SchemeSelector;
            authentication.DefaultChallengeScheme = AuthorizationServerDefaults.SchemeSelector;
            authentication.DefaultForbidScheme = AuthorizationServerDefaults.SchemeSelector;
        });
    }
}
