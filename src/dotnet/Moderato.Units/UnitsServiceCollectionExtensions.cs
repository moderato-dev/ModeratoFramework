using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Context;
using Moderato.StronglyTypedValues;
using Moderato.Units.Primitives;

namespace Moderato.Units;

/// <summary>Registers units, host-neutral.</summary>
public static class UnitsServiceCollectionExtensions
{
    /// <summary>Adds the scoped <see cref="IUnitContext"/>, which jobs and messages take along, and the value catalog
    /// with <see cref="UnitId"/> and <see cref="UnitSlug"/>. From then on every entity of every module declares its
    /// level (<c>UnitAssert.EveryEntityDeclaresItsUnit</c>).</summary>
    /// <param name="services">The services.</param>
    public static IServiceCollection AddModeratoUnits(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddStronglyTypedValues(UnitsStronglyTypedValues.Catalog);
        services.TryAddScoped<UnitContextAccessor>();
        services.TryAddScoped<IUnitContext>(provider => provider.GetRequiredService<UnitContextAccessor>());
        services.AddModeratoContext();
        services.AddContextCarrier<UnitContextCarrier>();
        return services;
    }
}
