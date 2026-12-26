using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.Context;
using Moderato.Localization;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Registers the request's user and tenant.</summary>
public static class RequestContextServiceCollectionExtensions
{
    /// <summary>Adds the context propagation (<see cref="ICurrentUser"/>) and
    /// <see cref="CurrentUserOptions"/>.</summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Changes the claim types.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoCurrentUser(
        this IServiceCollection services,
        Action<CurrentUserOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddModeratoContext();
        var options = services.AddOptions<CurrentUserOptions>();
        if (configure is not null)
            options.Configure(configure);
        return services;
    }

    /// <summary>Adds multi-tenancy, how requests name their tenant (<see cref="TenantResolutionBuilder"/>),
    /// <see cref="TenantSelection"/>, <see cref="TenantLinks"/> and the translations of
    /// <see cref="TenancyProblemCodes"/>. Register an <c>ITenantCatalog</c> too.</summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Chooses the resolvers: one or more, no default; call it again to add more.</param>
    public static IServiceCollection AddModeratoTenantResolution(
        this IServiceCollection services,
        Action<TenantResolutionBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddModeratoMultiTenancy();
        services.AddOptions<TenantResolutionOptions>().ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<
                IValidateOptions<TenantResolutionOptions>,
                TenantResolutionOptionsValidator>());
        services.TryAddScoped<TenantSelection>();
        services.TryAddScoped<RequestTenantFinder>();
        services.TryAddScoped<TenantLinks>();
        services.TryAddScoped<ITenantLinks>(provider => provider.GetRequiredService<TenantLinks>());
        services.Configure<ModeratoLocalizationOptions>(
            o => o.AddFrameworkResources(typeof(TenancyProblemCodes).Assembly));
        configure?.Invoke(new TenantResolutionBuilder(services));
        return services;
    }
}
