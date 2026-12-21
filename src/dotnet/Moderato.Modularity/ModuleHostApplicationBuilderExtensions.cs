using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Moderato.Modularity;

/// <summary>Adds modules to a host, explicitly and in order.</summary>
public static class ModuleHostApplicationBuilderExtensions
{
    /// <summary>
    /// Installs <typeparamref name="TModule"/> and records it in the <see cref="IModuleRegistry"/>.
    /// A module type or module name added twice, or a name that is not camelCase, is an
    /// <see cref="InvalidOperationException"/>.
    /// </summary>
    /// <typeparam name="TModule">The module.</typeparam>
    /// <param name="builder">The host builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static IHostApplicationBuilder AddModule<TModule>(this IHostApplicationBuilder builder)
        where TModule : class, IModule, new()
    {
        ArgumentNullException.ThrowIfNull(builder);

        var module = new TModule();
        GetRegistry(builder).Add(module);
        module.Install(builder.Services, builder.Configuration);
        return builder;
    }

    /// <summary>The modules added so far, for code that runs while the host is built.</summary>
    /// <param name="builder">The host builder.</param>
    /// <returns>The registry; empty when no module has been added.</returns>
    public static IModuleRegistry GetModuleRegistry(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return GetRegistry(builder);
    }

    private static ModuleRegistry GetRegistry(IHostApplicationBuilder builder)
    {
        if (builder.Properties.TryGetValue(typeof(ModuleRegistry), out var existing))
        {
            return (ModuleRegistry)existing;
        }

        var registry = new ModuleRegistry();
        builder.Properties[typeof(ModuleRegistry)] = registry;
        builder.Services.AddSingleton<IModuleRegistry>(registry);
        return registry;
    }
}
