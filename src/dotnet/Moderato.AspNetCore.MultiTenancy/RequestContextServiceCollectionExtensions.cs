using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.Context;
using Moderato.Localization;
using Moderato.MultiTenancy;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Registers the request's user and tenant.</summary>
public static class RequestContextServiceCollectionExtensions
{
    /// <summary>
    /// Adds the context propagation (<see cref="ICurrentUser"/>) and <see cref="CurrentUserOptions"/>.
    /// </summary>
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

    /// <summary>
    /// Adds multi-tenancy
    /// (<see cref="MultiTenancyServiceCollectionExtensions.AddModeratoMultiTenancy(IServiceCollection)"/>), the claim
    /// strategy as <see cref="ITenantResolver"/> (unless one is registered), <see cref="TenantSelection"/>, the options
    /// (validated on start) and the translations of <see cref="TenancyProblemCodes"/> (en, nl, fr, de; used by Moderato
    /// Problem Details). An <c>ITenantCatalog</c> must be registered too.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Changes the defaults.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoTenantResolution(
        this IServiceCollection services,
        Action<TenantResolutionOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddModeratoMultiTenancy();
        var options = services.AddOptions<TenantResolutionOptions>().ValidateOnStart();
        if (configure is not null)
            options.Configure(configure);
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<TenantResolutionOptions>>(
                new TenantResolutionOptionsValidator()));
        services.TryAddScoped<ITenantResolver>(provider =>
            new ClaimTenantResolver(provider.GetRequiredService<IOptions<TenantResolutionOptions>>().Value.ClaimType));
        services.TryAddScoped<TenantSelection>();
        services.Configure<ModeratoLocalizationOptions>(
            o => o.AddFrameworkResources(typeof(TenancyProblemCodes).Assembly));
        return services;
    }

    /// <summary>
    /// Adds tenant resolution with the project's strategy <typeparamref name="TResolver"/> (scoped) instead of the
    /// claim.
    /// </summary>
    /// <typeparam name="TResolver">The strategy.</typeparam>
    /// <param name="services">The services.</param>
    /// <param name="configure">Changes the defaults.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoTenantResolution<TResolver>(
        this IServiceCollection services,
        Action<TenantResolutionOptions>? configure = null)
        where TResolver : class, ITenantResolver
    {
        services.AddModeratoTenantResolution(configure);
        services.Replace(ServiceDescriptor.Scoped<ITenantResolver, TResolver>());
        return services;
    }
}
