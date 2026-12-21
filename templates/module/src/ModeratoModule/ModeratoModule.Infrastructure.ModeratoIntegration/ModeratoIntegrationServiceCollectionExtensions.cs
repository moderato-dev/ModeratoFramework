using Microsoft.Extensions.DependencyInjection;
using Moderato.Http;

namespace ModeratoModule.Infrastructure.ModeratoIntegration;

public static class ModeratoIntegrationServiceCollectionExtensions
{
    public static IServiceCollection AddModeratoIntegration(this IServiceCollection services)
    {
        services.AddModeratoHttpClient<ModeratoIntegrationClient>(ModeratoIntegrationClient.ClientName);
        return services;
    }
}
