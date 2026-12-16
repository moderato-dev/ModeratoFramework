using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Ids;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Registers what module endpoints need on the wire.</summary>
public static class EndpointsServiceCollectionExtensions
{
    /// <summary>
    /// Typed IDs are primitives in request and response JSON: one converter per ID of every catalog the modules register
    /// (<c>services.AddStronglyTypedIds(BankingStronglyTypedIds.Catalog)</c>), on the minimal API <see cref="JsonOptions"/> (also used for Problem Details
    /// and OpenAPI schemas). Route and query values bind through the generated <c>IParsable</c>. Also the web host's authorization
    /// (<c>AddAuthorization</c>: the policy evaluator for the module permissions, which modules declare with <c>AddAuthorizationCore</c> only so
    /// a worker host can install them too). Repeat calls add nothing.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoEndpoints(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(service => service.ServiceType == typeof(IdJsonOptions)))
            return services;

        services.AddSingleton(provider => new IdJsonOptions(provider.GetServices<IIdCatalog>()));
        services.AddSingleton<IConfigureOptions<JsonOptions>>(provider => provider.GetRequiredService<IdJsonOptions>());
        services.AddAuthorization();
        services.AddAnyPermissionHandler();
        return services;
    }
}
