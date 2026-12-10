using System.Text.Json.Serialization;

namespace Moderato.Ids.Json;

/// <summary>Registers an <see cref="IdJsonConverter{TId, TValue}"/> for every ID of a catalog.</summary>
public static class IdJsonConverterCollectionExtensions
{
    /// <summary>Adds one converter per ID in <paramref name="catalog"/> (e.g. <c>options.Converters.AddIds(BankingIds.Catalog)</c>).</summary>
    /// <param name="converters">The converter list, usually <c>JsonSerializerOptions.Converters</c>.</param>
    /// <param name="catalog">The generated catalog of a module.</param>
    public static void AddIds(this IList<JsonConverter> converters, IIdCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(converters);
        ArgumentNullException.ThrowIfNull(catalog);
        catalog.Accept(new ConverterVisitor(converters));
    }

    private sealed class ConverterVisitor(IList<JsonConverter> converters) : IIdVisitor
    {
        public void Visit<TId, TValue>()
            where TId : struct, IId<TId, TValue>
            where TValue : notnull =>
            converters.Add(new IdJsonConverter<TId, TValue>());
    }
}
