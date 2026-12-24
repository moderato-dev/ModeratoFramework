using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Modularity;
using Moderato.Modules.Settings.Infrastructure;

namespace Moderato.Modules.Settings;

/// <summary>Adds the settings module to a host.</summary>
public static class SettingsModuleHostApplicationBuilderExtensions
{
    /// <summary>Adds the <see cref="SettingsModule"/> with its database. The host also adds messaging
    /// (<c>AddModeratoMessaging</c>) and jobs (<c>AddModeratoJobs</c>), and lists
    /// <see cref="SettingsModule.ModuleName"/> in the audit module's <c>AuditedModules</c>. The database must be
    /// migrated: the values are loaded before the host starts.</summary>
    /// <exception cref="InvalidOperationException">No database.</exception>
    public static IHostApplicationBuilder AddSettingsModule(
        this IHostApplicationBuilder builder,
        Action<SettingsModuleBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var settings = new SettingsModuleBuilder();
        configure(settings);
        settings.Validate();
        builder.Services.AddSingleton(settings);
        return builder.AddModule<SettingsModule>();
    }
}
