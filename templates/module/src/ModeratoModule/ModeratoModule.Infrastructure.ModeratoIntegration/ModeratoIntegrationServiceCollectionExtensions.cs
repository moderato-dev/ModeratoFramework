using Microsoft.Extensions.DependencyInjection;
using Moderato.Http;

namespace ModeratoModule.Infrastructure.ModeratoIntegration;

/// <summary>Registers the integration: explicit, no scanning.</summary>
public static class ModeratoIntegrationServiceCollectionExtensions
{
    /// <summary>Adds <see cref="ModeratoIntegrationClient"/> with the Moderato HTTP pipeline.</summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoIntegration(this IServiceCollection services)
    {
        services.AddModeratoHttpClient<ModeratoIntegrationClient>(ModeratoIntegrationClient.ClientName);
        return services;
    }
}
