using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Testing.Integration;

/// <summary>
/// The test authentication scheme: integration tests sign in from request headers instead of a real IdP (ADR-0017: no
/// identity provider container in the devcontainer). Lives only in this test package and needs an explicit call;
/// <see cref="ModeratoWebApplicationFactory{TEntryPoint}"/> makes it. Refuses to run in Production.
/// </summary>
public static class TestAuthentication
{
    /// <summary>The scheme name.</summary>
    public const string SchemeName = "Moderato.Test";

    /// <summary>
    /// Adds the test scheme and makes it the default for authenticate, challenge and forbid, overriding the app's
    /// defaults (JWT bearer, cookies). Policies that name their own schemes keep them. Calling it twice adds it once.
    /// </summary>
    /// <param name="services">The app's services, after the app registered its own authentication.</param>
    /// <param name="configure">Changes the claim types the scheme issues.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddModeratoTestAuthentication(
        this IServiceCollection services, Action<TestAuthenticationOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(TestAuthenticationHandler)))
            return services;

        services.AddAuthentication().AddScheme<TestAuthenticationOptions, TestAuthenticationHandler>(
            SchemeName,
            configure);
        services.PostConfigure<AuthenticationOptions>(options =>
        {
            options.DefaultScheme = SchemeName;
            options.DefaultAuthenticateScheme = SchemeName;
            options.DefaultChallengeScheme = SchemeName;
            options.DefaultForbidScheme = SchemeName;
        });
        return services;
    }
}
