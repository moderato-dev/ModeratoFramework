using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.MultiTenancy;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Multi-tenancy for a web host in one line.</summary>
public static class MultiTenancyHostApplicationBuilderExtensions
{
    /// <summary>
    /// Adds multi-tenancy with the tenants from configuration (<c>Moderato:MultiTenancy:Tenants</c>) and the tenant of each request
    /// (<see cref="RequestContextServiceCollectionExtensions.AddModeratoTenantResolution(IServiceCollection, Action{TenantResolutionOptions}?)"/>);
    /// <c>UseModerato()</c> then resolves it after the current user.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Changes the tenant resolution defaults.</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddModeratoMultiTenancy(this IHostApplicationBuilder builder, Action<TenantResolutionOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddModeratoMultiTenancy(builder.Configuration);
        builder.Services.AddModeratoTenantResolution(configure);
        return builder;
    }
}
