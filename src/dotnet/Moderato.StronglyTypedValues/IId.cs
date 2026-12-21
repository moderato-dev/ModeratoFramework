namespace Moderato.StronglyTypedValues;

/// <summary>
/// A strongly typed ID: a struct wrapping one <typeparamref name="TValue"/>, without validation. Generated for every
/// <see cref="StronglyTypedIdAttribute"/> type.
/// </summary>
/// <typeparam name="TSelf">The ID type itself.</typeparam>
/// <typeparam name="TValue">The underlying value: <see cref="int"/>, <see cref="long"/>, <see cref="Guid"/> or
/// <see cref="string"/>.</typeparam>
public interface IId<TSelf, TValue> : IStronglyTypedValue<TSelf, TValue>
    where TSelf : struct, IId<TSelf, TValue>
    where TValue : notnull;
