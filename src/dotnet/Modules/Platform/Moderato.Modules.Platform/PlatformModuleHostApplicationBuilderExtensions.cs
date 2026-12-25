using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Modularity;
using Moderato.Modules.Platform.Infrastructure;

namespace Moderato.Modules.Platform;

/// <summary>Adds the platform module to a host.</summary>
public static class PlatformModuleHostApplicationBuilderExtensions
{
    /// <summary>Adds the <see cref="PlatformModule"/>. The host also adds messaging, the audit module (listing
    /// <see cref="PlatformModule.ModuleName"/> as audited), a job adapter when it has jobs, and
    /// <c>AddModeratoEndpoints</c> and <c>app.MapModules()</c> for the endpoints.</summary>
    /// <exception cref="InvalidOperationException">No database.</exception>
    public static IHostApplicationBuilder AddPlatformModule(
        this IHostApplicationBuilder builder,
        Action<PlatformModuleBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var settings = new PlatformModuleBuilder();
        configure(settings);
        settings.Validate();
        builder.Services.AddSingleton(settings);
        return builder.AddModule<PlatformModule>();
    }
}
