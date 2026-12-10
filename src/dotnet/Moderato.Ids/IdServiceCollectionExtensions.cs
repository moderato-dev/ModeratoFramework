using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Moderato.Ids;

/// <summary>Registers ID catalogs, so the API (JSON, OpenAPI) and database (EF Core converters) layers can read them.</summary>
public static class IdServiceCollectionExtensions
{
    /// <summary>
    /// Adds <paramref name="catalog"/> as a singleton <see cref="IIdCatalog"/> (e.g. <c>services.AddIds(BankingIds.Catalog)</c>
    /// in the module's <c>Install</c>). Layers enumerate <c>IEnumerable&lt;IIdCatalog&gt;</c>. The same catalog is added once.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="catalog">The generated catalog of a module.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddIds(this IServiceCollection services, IIdCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(catalog);

        services.TryAddEnumerable(ServiceDescriptor.Singleton(catalog));
        return services;
    }
}
