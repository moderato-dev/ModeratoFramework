using Banking.Domain.Customers;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Http;

namespace Banking.Infrastructure.Sanctions;

public static class SanctionsServiceCollectionExtensions
{
    public static IServiceCollection AddSanctionsScreening(this IServiceCollection services)
    {
        services.AddModeratoHttpClient<SanctionsScreeningClient>(SanctionsScreeningClient.ClientName);
        services.AddScoped<ISanctionsScreening>(provider => provider.GetRequiredService<SanctionsScreeningClient>());
        return services;
    }
}
