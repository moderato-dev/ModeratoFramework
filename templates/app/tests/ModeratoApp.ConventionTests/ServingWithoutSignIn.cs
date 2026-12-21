using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modularity;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// The app has no user sign-in (<c>--auth none</c>, ADR-0036): no authentication scheme, so an endpoint that requires
/// authorization fails for everyone. The app's module endpoints allow anonymous access (<c>moderato-feature
/// --allow-anonymous</c>); framework modules (audit) keep their permissions: they answer 401 without sign-in.
/// </summary>
public sealed class ServingWithoutSignIn(
    AppHost host
) : IClassFixture<AppHost>
{
    [Fact]
    public void Every_endpoint_of_the_app_modules_allows_anonymous_access()
    {
        var frameworkModules = host.Services.GetRequiredService<IModuleRegistry>().Modules
            .OfType<IFrameworkModule>()
            .Select(module => module.Name)
            .ToHashSet(StringComparer.Ordinal);

        var requiringAUser = host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(
                endpoint => endpoint.Metadata.GetMetadata<ModuleEndpointMetadata>() is { } module
                    && !frameworkModules.Contains(
                    module.ModuleName))
            .Where(endpoint => (endpoint.Metadata.GetMetadata<IAuthorizeData>() is not null || endpoint.Metadata
            .GetMetadata<AuthorizationPolicy>() is not null)
                && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Select(
                endpoint => endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName
                    ?? endpoint.DisplayName)
            .ToList();

        Assert.True(requiringAUser.Count == 0,
            "Without sign-in these endpoints require authorization, which nobody can satisfy: "
            + $"{string.Join(", ", requiringAUser)}. "
            + "Replace RequireAuthorization with AllowAnonymous() (moderato-feature --allow-anonymous).");
    }

    [Fact]
    public void No_fallback_policy_requires_authorization_for_every_endpoint()
    {
        var authorization = host.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value;

        Assert.Null(authorization.FallbackPolicy);
    }
}
