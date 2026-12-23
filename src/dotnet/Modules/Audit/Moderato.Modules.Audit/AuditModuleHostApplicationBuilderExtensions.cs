using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Modularity;
using Moderato.Modules.Audit.Infrastructure;

namespace Moderato.Modules.Audit;

/// <summary>Adds the audit module to a host.</summary>
public static class AuditModuleHostApplicationBuilderExtensions
{
    /// <summary>
    /// Adds the <see cref="AuditModule"/> (<c>builder.AddModule</c>) with its settings: the audited modules, listed
    /// explicitly, and its database. The host also adds messaging (<c>AddModeratoMessaging</c>) and, for the endpoint,
    /// <c>AddModeratoEndpoints</c>
    /// and <c>app.MapModules()</c>.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">The settings, e.g. <c>audit =>
    /// audit.AuditedModules("banking").UseSqlServer(connectionString)</c>.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="InvalidOperationException">No database. No audited module is fine: a host without modules yet
    /// audits nothing.</exception>
    public static IHostApplicationBuilder AddAuditModule(
        this IHostApplicationBuilder builder,
        Action<AuditModuleBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var settings = new AuditModuleBuilder();
        configure(settings);
        settings.Validate();
        builder.Services.AddSingleton(settings);
        return builder.AddModule<AuditModule>();
    }
}
