using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Units.Abstractions;

namespace Moderato.EntityFrameworkCore.Units;

/// <summary>Registers the units an app stores.</summary>
public static class UnitTreeServiceCollectionExtensions
{
    /// <summary>The units of the app are the unit types <typeparamref name="TDbContext"/> maps with <c>IsUnit()</c>:
    /// adds the scoped <see cref="IUnitTree"/>. Kept in memory per tenant; a unit saved through the DbContext
    /// (<c>UseUnitIsolation()</c>) shows at once.</summary>
    /// <typeparam name="TDbContext">The DbContext of the module that manages the units.</typeparam>
    /// <param name="services">The services.</param>
    public static IServiceCollection AddUnitTree<TDbContext>(this IServiceCollection services)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(provider => new UnitTreeCache(provider.GetRequiredService<TimeProvider>()));
        services.AddScoped<IUnitTree, DbContextUnitTree<TDbContext>>();
        return services;
    }
}
