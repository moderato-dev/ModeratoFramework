using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Moderato.StronglyTypedValues;

namespace Moderato.EntityFrameworkCore.StronglyTypedValues;

/// <summary>
/// Maps strongly typed values to their underlying column type, for every type of the registered catalogs.
/// </summary>
public static class StronglyTypedValueModelConfigurationBuilderExtensions
{
    /// <summary>
    /// Registers a <see cref="StronglyTypedValueConverter{TSelf, TValue}"/> for every strongly typed value of
    /// <paramref name="catalogs"/>: properties (keys, foreign keys, nullable IDs), the elements of a primitive
    /// collection (<c>List&lt;OrderId&gt;</c>, a JSON array) and query parameters. A single-property primary key of an
    /// <c>int</c>/<c>long</c> ID becomes an identity column, unless the ID names an <c>Owner</c> (assigned elsewhere,
    /// ADR-0043); <c>Guid</c> and <c>string</c> IDs are assigned by the domain. Call it in
    /// <c>DbContext.ConfigureConventions</c> with the <c>IEnumerable&lt;IStronglyTypedValueCatalog&gt;</c> the
    /// DbContext gets from DI (<c>services.AddStronglyTypedValues(catalog)</c> per module).
    /// </summary>
    /// <param name="configurationBuilder">The pre-convention model configuration.</param>
    /// <param name="catalogs">The registered catalogs.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static ModelConfigurationBuilder UseStronglyTypedValues(
        this ModelConfigurationBuilder configurationBuilder,
        IEnumerable<IStronglyTypedValueCatalog> catalogs)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        ArgumentNullException.ThrowIfNull(catalogs);

        var visitor = new ConversionVisitor(configurationBuilder);
        foreach (var catalog in catalogs)
        {
            catalog.Accept(visitor);
        }

        configurationBuilder.Conventions.Add(_ => new IdentityKeyConvention(visitor.IdentityIds));
        configurationBuilder.Conventions.Add(_ => new ElementConversionConvention(visitor.Converters));
        return configurationBuilder;
    }

    private sealed class ConversionVisitor(
        ModelConfigurationBuilder configurationBuilder
    ) : IStronglyTypedValueVisitor
    {
        public HashSet<Type> IdentityIds { get; } = [];

        public Dictionary<Type, Func<ValueConverter>> Converters { get; } = [];

        public void VisitId<TId, TValue>(string? owner)
            where TId : struct, IId<TId, TValue>
            where TValue : notnull
        {
            Convert<TId, TValue>();
            if (owner is null && (typeof(TValue) == typeof(long) || typeof(TValue) == typeof(int)))
            {
                IdentityIds.Add(typeof(TId));
            }
        }

        public void VisitValueObject<TValueObject, TValue>()
            where TValueObject : struct, IValueObject<TValueObject, TValue>
            where TValue : notnull =>
            Convert<TValueObject, TValue>();

        private void Convert<TSelf, TValue>()
            where TSelf : struct, IStronglyTypedValue<TSelf, TValue>
            where TValue : notnull
        {
            configurationBuilder.Properties<TSelf>().HaveConversion<StronglyTypedValueConverter<TSelf, TValue>>();
            configurationBuilder.DefaultTypeMapping<TSelf>()
                .HasConversion<StronglyTypedValueConverter<TSelf, TValue>>();
            Converters[typeof(TSelf)] = static () => new StronglyTypedValueConverter<TSelf, TValue>();
        }
    }
}
