using Microsoft.Extensions.Hosting;
using Moderato.MultiTenancy;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Multi-tenancy for a web host in one call.</summary>
public static class MultiTenancyHostApplicationBuilderExtensions
{
    /// <summary>Adds multi-tenancy with the tenants from configuration (<c>Moderato:MultiTenancy:Tenants</c>) and the
    /// tenant of each request; <c>UseModerato()</c> then resolves it.</summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Chooses how requests name their tenant: one or more, no default. The app does not start
    /// without a choice.</param>
    public static IHostApplicationBuilder AddModeratoMultiTenancy(
        this IHostApplicationBuilder builder,
        Action<TenantResolutionBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddModeratoMultiTenancy(builder.Configuration);
        builder.Services.AddModeratoTenantResolution(configure);
        return builder;
    }
}
