using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Idempotency.Abstractions;
using Moderato.Localization;

namespace Moderato.AspNetCore.Idempotency;

/// <summary>Registers HTTP idempotency.</summary>
public static class IdempotencyServiceCollectionExtensions
{
    /// <summary>
    /// Adds the options (validated on start) and <see cref="TimeProvider.System"/> unless a <see cref="TimeProvider"/>
    /// is registered, and the translations of <see cref="IdempotencyProblemCodes"/> (en, nl, fr, de; used by Moderato
    /// Problem Details). A store is needed too: <see cref="AddInMemoryIdempotencyStore"/> or a module's database store.
    /// Outside Development, the start fails when an idempotent endpoint of a module (<c>MapModules()</c>) has no store
    /// keyed by its module name.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Changes the defaults.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddModeratoIdempotency(
        this IServiceCollection services,
        Action<IdempotencyOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = services.AddOptions<IdempotencyOptions>().ValidateOnStart();
        if (configure is not null)
            options.Configure(configure);
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<IdempotencyOptions>>(new IdempotencyOptionsValidator()));
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, IdempotencyStoreCheck>(
            provider => new IdempotencyStoreCheck(provider, provider.GetRequiredService<IHostEnvironment>())));
        services.Configure<ModeratoLocalizationOptions>(
            o => o.AddFrameworkResources(typeof(IdempotencyProblemCodes).Assembly));
        return services;
    }

    /// <summary>
    /// Adds the <see cref="InMemoryIdempotencyStore"/> as the default <see cref="IIdempotencyStore"/> (tests,
    /// development).
    /// </summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddInMemoryIdempotencyStore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(provider => new InMemoryIdempotencyStore(provider.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton<IIdempotencyStore>(
            provider => provider.GetRequiredService<InMemoryIdempotencyStore>());
        return services;
    }
}
