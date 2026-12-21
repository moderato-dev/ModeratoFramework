using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Moderato.StronglyTypedValues;

/// <summary>
/// Registers catalogs of strongly typed values, so the API (OpenAPI) and database (EF Core converters) layers can read
/// them.
/// </summary>
public static class StronglyTypedValueServiceCollectionExtensions
{
    /// <summary>
    /// Adds each of <paramref name="catalogs"/> as a singleton <see cref="IStronglyTypedValueCatalog"/>
    /// (e.g. <c>services.AddStronglyTypedValues(BankingStronglyTypedValues.Catalog)</c> in the module's
    /// <c>Install</c>). Layers enumerate <c>IEnumerable&lt;IStronglyTypedValueCatalog&gt;</c>. The same catalog is
    /// added once.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="catalogs">The generated catalogs, usually the one of the module.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddStronglyTypedValues(
        this IServiceCollection services,
        params IStronglyTypedValueCatalog[] catalogs)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(catalogs);

        foreach (var catalog in catalogs)
        {
            ArgumentNullException.ThrowIfNull(catalog, nameof(catalogs));
            services.TryAddEnumerable(ServiceDescriptor.Singleton(catalog));
        }

        return services;
    }
}
