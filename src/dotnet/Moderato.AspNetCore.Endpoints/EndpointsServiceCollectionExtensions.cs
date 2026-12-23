using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Registers what module endpoints need on the wire.</summary>
public static class EndpointsServiceCollectionExtensions
{
    /// <summary>Adds the web host's authorization and permission handler, and makes contract members required on the
    /// wire: an absent or <c>null</c> non-nullable member is a 400. Repeat calls add nothing.</summary>
    /// <param name="services">The services.</param>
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
