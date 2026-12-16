namespace Moderato.Ids;

/// <summary>
/// A strongly typed ID: a struct wrapping one <typeparamref name="TValue"/>. Generated for every <see cref="StronglyTypedIdAttribute"/> type.
/// Parsing and <see cref="object.ToString"/> use the raw value in the invariant culture and round-trip.
/// </summary>
/// <typeparam name="TSelf">The ID type itself.</typeparam>
/// <typeparam name="TValue">The underlying value: <see cref="int"/>, <see cref="long"/>, <see cref="Guid"/> or <see cref="string"/>.</typeparam>
public interface IId<TSelf, TValue> : IEquatable<TSelf>, ISpanParsable<TSelf>
    where TSelf : struct, IId<TSelf, TValue>
    where TValue : notnull
{
    /// <summary>Gets the underlying value.</summary>
    TValue Value { get; }

    /// <summary>Wraps an underlying value without validation (persistence, serialization, generic code).</summary>
    /// <param name="value">The underlying value.</param>
    /// <returns>The ID.</returns>
    static abstract TSelf From(TValue value);
}
