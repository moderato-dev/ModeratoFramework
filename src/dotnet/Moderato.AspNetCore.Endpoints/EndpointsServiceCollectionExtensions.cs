using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Registers what module endpoints need on the wire.</summary>
public static class EndpointsServiceCollectionExtensions
{
    /// <summary>
    /// Adds the web host's authorization (<c>AddAuthorization</c>: the policy evaluator for the module permissions,
    /// which modules declare with <c>AddAuthorizationCore</c> only so a worker host can install them too) and the
    /// permission handler, and makes contract members required on the wire: the minimal API JSON options respect
    /// required constructor parameters and nullable annotations, so an absent or <c>null</c> non-nullable member (a
    /// value object System.Text.Json would leave <c>default</c>) is a 400. Strongly typed values need no registration:
    /// each carries its generated <c>[JsonConverter]</c>; route and query values bind through the generated
    /// <c>IParsable</c>. Repeat calls add nothing.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoEndpoints(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddAuthorization();
        services.AddAnyPermissionHandler();
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.RespectRequiredConstructorParameters = true;
            options.SerializerOptions.RespectNullableAnnotations = true;
        });
        return services;
    }
}
