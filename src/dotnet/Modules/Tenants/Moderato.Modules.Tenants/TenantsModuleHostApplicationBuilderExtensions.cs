using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Modularity;
using Moderato.Modules.Tenants.Infrastructure;

namespace Moderato.Modules.Tenants;

/// <summary>Adds the tenant module to a host.</summary>
public static class TenantsModuleHostApplicationBuilderExtensions
{
    /// <summary>Adds the <see cref="TenantsModule"/>; its catalog replaces the tenants of the configuration. Add it to
    /// every host, workers too: jobs and messages of a suspended tenant wait there.</summary>
    /// <exception cref="InvalidOperationException">A choice is missing: the database, who creates tenants or the old
    /// slug after a rename.</exception>
    public static IHostApplicationBuilder AddTenantsModule(
        this IHostApplicationBuilder builder,
        Action<TenantsModuleBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var settings = new TenantsModuleBuilder();
        configure(settings);
        settings.Validate();
        builder.Services.AddSingleton(settings);
        return builder.AddModule<TenantsModule>();
    }
}
