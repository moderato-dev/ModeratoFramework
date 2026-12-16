using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Moderato.Ids;

/// <summary>Registers ID catalogs, so the API (JSON, OpenAPI) and database (EF Core converters) layers can read them.</summary>
public static class IdServiceCollectionExtensions
{
    /// <summary>
    /// Adds each of <paramref name="catalogs"/> as a singleton <see cref="IIdCatalog"/>
    /// (e.g. <c>services.AddStronglyTypedIds(BankingStronglyTypedIds.Catalog)</c> in the module's <c>Install</c>).
    /// Layers enumerate <c>IEnumerable&lt;IIdCatalog&gt;</c>. The same catalog is added once.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="catalogs">The generated catalogs, usually the one of the module.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddStronglyTypedIds(this IServiceCollection services, params IIdCatalog[] catalogs)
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
