namespace Moderato.StronglyTypedValues;

/// <summary>
/// A strongly typed value: a <c>readonly partial record struct</c> wrapping one <typeparamref name="TValue"/>,
/// generated from <see cref="StronglyTypedIdAttribute"/> (<see cref="IId{TSelf, TValue}"/>) or
/// <see cref="ValueObjectAttribute{TValue}"/> (<see cref="IValueObject{TSelf, TValue}"/>). Parsing and
/// <see cref="object.ToString"/> use the raw value in the invariant culture and round-trip.
/// </summary>
/// <typeparam name="TSelf">The type itself.</typeparam>
/// <typeparam name="TValue">The underlying value.</typeparam>
public interface IStronglyTypedValue<TSelf, TValue> : IEquatable<TSelf>, ISpanParsable<TSelf>
    where TSelf : struct, IStronglyTypedValue<TSelf, TValue>
    where TValue : notnull
{
    /// <summary>Gets the underlying value.</summary>
    TValue Value { get; }

    /// <summary>Wraps an underlying value without validation (persistence, generic code).</summary>
    /// <param name="value">The underlying value.</param>
    /// <returns>The strongly typed value.</returns>
    static abstract TSelf From(TValue value);
}
