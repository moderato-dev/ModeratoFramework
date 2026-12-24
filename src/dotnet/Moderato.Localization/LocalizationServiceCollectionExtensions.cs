using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;

namespace Moderato.Localization;

/// <summary>Registers Moderato localization (JSON + ICU).</summary>
public static class LocalizationServiceCollectionExtensions
{
    /// <summary>Adds <c>IStringLocalizer&lt;T&gt;</c> and <see cref="DomainErrorLocalizer"/> over JSON locale files.
    /// Call once per module with its own resources; options accumulate. Do not combine with the resx-based
    /// <c>AddLocalization()</c>.</summary>
    public static IServiceCollection AddModeratoLocalization(
        this IServiceCollection services,
        Action<ModeratoLocalizationOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        _ = services.AddOptions().Configure(configure);
        services.TryAddSingleton<JsonStringLocalizerFactory>();
        services.TryAddSingleton<IStringLocalizerFactory>(
            provider => provider.GetRequiredService<JsonStringLocalizerFactory>());
        services.TryAddTransient(typeof(IStringLocalizer<>), typeof(StringLocalizer<>));
        services.TryAddSingleton<DomainErrorLocalizer>();
        return services;
    }
}
