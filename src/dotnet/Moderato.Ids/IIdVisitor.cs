namespace Moderato.Ids;

/// <summary>
/// Receives every ID of an <see cref="IIdCatalog"/> as type arguments, so generic code (converters, schemas) can be built
/// per ID without reflection. Keep the visitor's own state (e.g. a list of converters) in the visitor.
/// </summary>
public interface IIdVisitor
{
    /// <summary>Called once per ID.</summary>
    /// <typeparam name="TId">The ID type.</typeparam>
    /// <typeparam name="TValue">Its underlying value type.</typeparam>
    void Visit<TId, TValue>()
        where TId : struct, IId<TId, TValue>
        where TValue : notnull;
}
