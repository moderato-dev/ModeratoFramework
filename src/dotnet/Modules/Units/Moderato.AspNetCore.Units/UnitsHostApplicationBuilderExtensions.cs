using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Localization;
using Moderato.Units;

namespace Moderato.AspNetCore.Units;

/// <summary>Units for a web host in one call.</summary>
public static class UnitsHostApplicationBuilderExtensions
{
    /// <summary>Adds units and the unit of each request; <c>UseModerato()</c> then resolves it. A worker host only adds
    /// <c>services.AddModeratoUnits()</c>.</summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Chooses how requests name their unit, no default. The app does not start without a
    /// choice.</param>
    public static IHostApplicationBuilder AddModeratoUnits(
        this IHostApplicationBuilder builder,
        Action<UnitResolutionBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddModeratoUnitResolution(configure);
        return builder;
    }

    /// <summary>The same as <see cref="AddModeratoUnits"/>, for a host built in a test.</summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Chooses how requests name their unit.</param>
    public static IServiceCollection AddModeratoUnitResolution(
        this IServiceCollection services,
        Action<UnitResolutionBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddModeratoUnits();
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<UnitResolutionOptions>().ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<UnitResolutionOptions>, UnitResolutionOptionsValidator>());
        services.TryAddScoped<RequestUnitFinder>();
        services.TryAddScoped<UnitLinks>();
        services.AddExceptionHandler<UnitArchivedExceptionHandler>();
        services.Configure<ModeratoLocalizationOptions>(
            options => options.AddFrameworkResources(typeof(UnitProblemCodes).Assembly));
        configure(new UnitResolutionBuilder(services));
        return services;
    }
}
