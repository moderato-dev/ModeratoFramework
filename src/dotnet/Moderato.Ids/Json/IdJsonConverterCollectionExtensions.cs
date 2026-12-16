using System.Text.Json.Serialization;

namespace Moderato.Ids.Json;

/// <summary>Registers an <see cref="IdJsonConverter{TId, TValue}"/> for every ID of a catalog.</summary>
public static class IdJsonConverterCollectionExtensions
{
    /// <summary>
    /// Adds one converter per ID in <paramref name="catalogs"/>
    /// (e.g. <c>options.Converters.AddStronglyTypedIds(BankingStronglyTypedIds.Catalog)</c>).
    /// </summary>
    /// <param name="converters">The converter list, usually <c>JsonSerializerOptions.Converters</c>.</param>
    /// <param name="catalogs">The generated catalogs.</param>
    public static void AddStronglyTypedIds(this IList<JsonConverter> converters, params IIdCatalog[] catalogs)
    {
        ArgumentNullException.ThrowIfNull(converters);
        ArgumentNullException.ThrowIfNull(catalogs);

        var visitor = new ConverterVisitor(converters);
        foreach (var catalog in catalogs)
        {
            ArgumentNullException.ThrowIfNull(catalog, nameof(catalogs));
            catalog.Accept(visitor);
        }
    }

    private sealed class ConverterVisitor(IList<JsonConverter> converters) : IIdVisitor
    {
        public void Visit<TId, TValue>()
            where TId : struct, IId<TId, TValue>
            where TValue : notnull =>
            converters.Add(new IdJsonConverter<TId, TValue>());
    }
}
