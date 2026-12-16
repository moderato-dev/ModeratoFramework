using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Registers what module endpoints need on the wire.</summary>
public static class EndpointsServiceCollectionExtensions
{
    /// <summary>
    /// Adds the web host's authorization (<c>AddAuthorization</c>: the policy evaluator for the module permissions, which
    /// modules declare with <c>AddAuthorizationCore</c> only so a worker host can install them too) and the permission handler.
    /// Strongly typed values need no registration here: each carries its generated <c>[JsonConverter]</c>, and route and query
    /// values bind through the generated <c>IParsable</c>. Repeat calls add nothing.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoEndpoints(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddAuthorization();
        services.AddAnyPermissionHandler();
        return services;
    }
}
