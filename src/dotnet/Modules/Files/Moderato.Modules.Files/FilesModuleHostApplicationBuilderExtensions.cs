using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Modularity;
using Moderato.Modules.Files.Infrastructure;

namespace Moderato.Modules.Files;

/// <summary>Adds the files module to a host.</summary>
public static class FilesModuleHostApplicationBuilderExtensions
{
    /// <summary>Adds the <see cref="FilesModule"/> with its settings. The host also adds the storage
    /// (<c>AddModeratoFiles</c>), messaging and jobs.</summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">The modules that use it, and its database.</param>
    /// <exception cref="InvalidOperationException">No module or no database.</exception>
    public static IHostApplicationBuilder AddFilesModule(
        this IHostApplicationBuilder builder,
        Action<FilesModuleBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var settings = new FilesModuleBuilder();
        configure(settings);
        settings.Validate();
        builder.Services.AddSingleton(settings);
        return builder.AddModule<FilesModule>();
    }
}
