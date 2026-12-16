using Microsoft.EntityFrameworkCore;
using Moderato.Ids;

namespace Moderato.EntityFrameworkCore.Ids;

/// <summary>Maps strongly typed IDs to their underlying column type, for every ID of the registered catalogs.</summary>
public static class IdModelConfigurationBuilderExtensions
{
    /// <summary>
    /// Registers an <see cref="IdValueConverter{TId, TValue}"/> for every ID of <paramref name="catalogs"/>: properties
    /// (keys, foreign keys, nullable IDs) and query parameters. A single-property primary key of an <c>int</c>/<c>long</c> ID
    /// becomes an identity column; <c>Guid</c> and <c>string</c> IDs are assigned by the domain. Call it in
    /// <c>DbContext.ConfigureConventions</c> with the <c>IEnumerable&lt;IIdCatalog&gt;</c> the DbContext gets from DI
    /// (<c>services.AddStronglyTypedIds(catalog)</c> per module).
    /// </summary>
    /// <param name="configurationBuilder">The pre-convention model configuration.</param>
    /// <param name="catalogs">The registered ID catalogs.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static ModelConfigurationBuilder UseStronglyTypedIds(this ModelConfigurationBuilder configurationBuilder, IEnumerable<IIdCatalog> catalogs)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        ArgumentNullException.ThrowIfNull(catalogs);

        var visitor = new ConversionVisitor(configurationBuilder);
        foreach (var catalog in catalogs)
        {
            catalog.Accept(visitor);
        }

        configurationBuilder.Conventions.Add(_ => new IdentityKeyConvention(visitor.IdentityIds));
        return configurationBuilder;
    }

    private sealed class ConversionVisitor(ModelConfigurationBuilder configurationBuilder) : IIdVisitor
    {
        public HashSet<Type> IdentityIds { get; } = [];

        public void Visit<TId, TValue>()
            where TId : struct, IId<TId, TValue>
            where TValue : notnull
        {
            configurationBuilder.Properties<TId>().HaveConversion<IdValueConverter<TId, TValue>>();
            configurationBuilder.DefaultTypeMapping<TId>().HasConversion<IdValueConverter<TId, TValue>>();
            if (typeof(TValue) == typeof(long) || typeof(TValue) == typeof(int))
            {
                IdentityIds.Add(typeof(TId));
            }
        }
    }
}
