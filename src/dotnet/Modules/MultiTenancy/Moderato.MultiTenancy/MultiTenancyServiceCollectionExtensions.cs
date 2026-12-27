using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.StronglyTypedValues;

namespace Moderato.MultiTenancy;

/// <summary>Registers multi-tenancy, host-neutral.</summary>
public static class MultiTenancyServiceCollectionExtensions
{
    /// <summary>Adds the scoped <see cref="ITenantContext"/>, the tenant carrier and the value catalog with
    /// <see cref="TenantId"/> and <see cref="TenantSlug"/>. Adds no tenant catalog: use the overload with
    /// configuration, or register the <see cref="ITenantCatalog"/> of a tenant management module.</summary>
    /// <param name="services">The services.</param>
    public static IServiceCollection AddModeratoMultiTenancy(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddModeratoContext();
        services.AddStronglyTypedValues(MultiTenancyStronglyTypedValues.Catalog);
        services.TryAddScoped<TenantContextAccessor>();
        services.TryAddScoped<ITenantContext>(provider => provider.GetRequiredService<TenantContextAccessor>());
        services.AddContextGate(provider => new SuspendedTenantGate(provider.GetService<ITenantCatalog>()));
        return services.AddContextCarrier(
            provider => new TenantContextCarrier(provider.GetRequiredService<ITenantContext>()));
    }

    /// <summary>Adds multi-tenancy with the tenants from configuration section
    /// <see cref="MultiTenancyOptions.SectionName"/> as the <see cref="ITenantCatalog"/>, validated on start.</summary>
    /// <param name="services">The services.</param>
    /// <param name="configuration">The root configuration.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoMultiTenancy(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModeratoMultiTenancy();
        services.AddOptions<MultiTenancyOptions>()
            .Configure(options => Bind(configuration.GetSection(MultiTenancyOptions.SectionName), options))
            .ValidateOnStart();
        var catalog = ServiceDescriptor.Singleton<ITenantCatalog>(provider =>
            new ConfigurationTenantCatalog(provider.GetRequiredService<IOptions<MultiTenancyOptions>>().Value));
        services.TryAdd(catalog);
        // The tenant module, or a catalog of the app, replaces this one: then the configured list is not used.
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<MultiTenancyOptions>>(
                new MultiTenancyOptionsValidator(() => services.Contains(catalog))));
        return services;
    }

    // Bound by hand: Microsoft.Extensions.Configuration.Binder is not part of the base framework.
    private static void Bind(IConfigurationSection section, MultiTenancyOptions options)
    {
        foreach (var tenant in section.GetSection(nameof(MultiTenancyOptions.Tenants)).GetChildren())
        {
            options.Tenants.Add(new TenantOptions
            {
                Id = tenant[nameof(TenantOptions.Id)] ?? string.Empty,
                Slug = tenant[nameof(TenantOptions.Slug)] ?? string.Empty,
                Name = tenant[nameof(TenantOptions.Name)] ?? string.Empty,
            });
        }
    }
}
