using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Units.Abstractions;

namespace Moderato.EntityFrameworkCore.Units;

/// <summary>Registers the units an app stores.</summary>
public static class UnitTreeServiceCollectionExtensions
{
    /// <summary>Adds <see cref="IUnitTree"/> and <see cref="IUnits"/> for the unit types mapped with
    /// <c>IsUnit()</c>.</summary>
    /// <typeparam name="TDbContext">The DbContext of the module that manages the units.</typeparam>
    /// <param name="services">The services.</param>
    /// <param name="configure">What happens to the old slug after a rename; without it no slug changes.</param>
    public static IServiceCollection AddUnitTree<TDbContext>(
        this IServiceCollection services,
        Action<UnitTreeBuilder>? configure = null)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(provider => new UnitTreeCache(provider.GetRequiredService<TimeProvider>()));
        services.AddScoped<IUnitTree, DbContextUnitTree<TDbContext>>();
        var builder = new UnitTreeBuilder();
        configure?.Invoke(builder);
        services.AddScoped<IUnits>(provider => new DbContextUnits<TDbContext>(
            provider.GetRequiredService<TDbContext>(),
            provider.GetRequiredService<IUnitTree>(),
            builder.FormerSlugs,
            provider.GetRequiredService<TimeProvider>()));
        return services;
    }
}
