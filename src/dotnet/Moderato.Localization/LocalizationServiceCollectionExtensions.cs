using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;

namespace Moderato.Localization;

/// <summary>Registers Moderato localization (JSON + ICU).</summary>
public static class LocalizationServiceCollectionExtensions
{
    /// <summary>
    /// Adds <see cref="IStringLocalizerFactory"/> (<see cref="JsonStringLocalizerFactory"/>),
    /// <c>IStringLocalizer&lt;T&gt;</c>
    /// and <see cref="DomainErrorLocalizer"/>, all singletons except the transient <c>IStringLocalizer&lt;T&gt;</c>.
    /// Call once per module with its own resources; options accumulate. Do not combine with the resx-based
    /// <c>AddLocalization()</c>.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Registers resources: <c>o =&gt; o.AddResources(BankingMessages.Assembly,
    /// BankingMessages.GetParameters)</c>.</param>
    /// <returns>The same services, for chaining.</returns>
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
