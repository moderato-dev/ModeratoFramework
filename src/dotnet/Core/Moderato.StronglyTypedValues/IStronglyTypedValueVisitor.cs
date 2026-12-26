namespace Moderato.StronglyTypedValues;

/// <summary>
/// Receives every strongly typed value of an <see cref="IStronglyTypedValueCatalog"/> as type arguments, so generic
/// code (converters, schemas) can be built per type without reflection. Keep the visitor's own state (e.g. a list of
/// converters) in the visitor.
/// </summary>
public interface IStronglyTypedValueVisitor
{
    /// <summary>Called once per ID.</summary>
    /// <typeparam name="TId">The ID type.</typeparam>
    /// <typeparam name="TValue">Its underlying value type.</typeparam>
    /// <param name="owner">Who assigns the ID when another module or system does
    /// (<see cref="StronglyTypedIdAttribute.Owner"/>); otherwise <see langword="null"/>.</param>
    void VisitId<TId, TValue>(string? owner)
        where TId : struct, IId<TId, TValue>
        where TValue : notnull;

    /// <summary>Called once per value object.</summary>
    /// <typeparam name="TValueObject">The value object type.</typeparam>
    /// <typeparam name="TValue">Its underlying value type.</typeparam>
    void VisitValueObject<TValueObject, TValue>()
        where TValueObject : struct, IValueObject<TValueObject, TValue>
        where TValue : notnull;
}
