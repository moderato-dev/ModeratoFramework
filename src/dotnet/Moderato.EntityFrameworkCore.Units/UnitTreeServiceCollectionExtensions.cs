using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Units.Abstractions;

namespace Moderato.EntityFrameworkCore.Units;

/// <summary>Registers the units an app stores.</summary>
public static class UnitTreeServiceCollectionExtensions
{
    /// <summary>The units of the app are the unit types <typeparamref name="TDbContext"/> maps with <c>IsUnit()</c>:
    /// adds the scoped <see cref="IUnitTree"/> and <see cref="IUnits"/>. Kept in memory per tenant; a unit saved through the DbContext
    /// (<c>UseUnitIsolation()</c>) shows at once.</summary>
    /// <typeparam name="TDbContext">The DbContext of the module that manages the units.</typeparam>
    /// <param name="services">The services.</param>
    /// <param name="configure">Chooses what happens to the old slug of a renamed unit; without it
    /// <see cref="IUnits.RenameAsync"/> refuses to change a slug.</param>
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
