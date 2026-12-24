using System.Diagnostics.CodeAnalysis;
using Moderato.Results;

namespace Moderato.StronglyTypedValues;

/// <summary>A generated value object: a <see cref="IStronglyTypedValue{TSelf, TValue}"/> whose values are validated.
/// Generated for every <see cref="ValueObjectAttribute{TValue}"/> type; the type's own <c>Create</c> returns the
/// specific error type.</summary>
/// <typeparam name="TSelf">The value object itself.</typeparam>
/// <typeparam name="TValue">The underlying value.</typeparam>
public interface IValueObject<TSelf, TValue> : IStronglyTypedValue<TSelf, TValue>
    where TSelf : struct, IValueObject<TSelf, TValue>
    where TValue : notnull
{
    /// <summary>Normalizes and validates <paramref name="value"/>: for generic code (converters) that does not know the
    /// error type.</summary>
    /// <returns>Whether the input is valid.</returns>
    static abstract bool TryCreate(TValue value, out TSelf result, [NotNullWhen(false)] out DomainError? domainError);
}
