using Banking.Domain.Customers;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Http;

namespace Banking.Infrastructure.Sanctions;

/// <summary>Registers the sanctions screening adapter.</summary>
public static class SanctionsServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="SanctionsScreeningClient"/> as <see cref="ISanctionsScreening"/> over the Moderato HTTP client
    /// <see cref="SanctionsScreeningClient.ClientName"/> (resilience, telemetry, no context to the third party). The
    /// base address and timeouts come from <c>Moderato:Http:Clients:sanctions</c>.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddSanctionsScreening(this IServiceCollection services)
    {
        services.AddModeratoHttpClient<SanctionsScreeningClient>(SanctionsScreeningClient.ClientName);
        services.AddScoped<ISanctionsScreening>(provider => provider.GetRequiredService<SanctionsScreeningClient>());
        return services;
    }
}
