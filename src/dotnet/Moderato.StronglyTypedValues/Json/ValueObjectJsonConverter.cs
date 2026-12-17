using System.Text.Json;
using Moderato.Results;

namespace Moderato.StronglyTypedValues.Json;

/// <summary>
/// The JSON converter base of a value object: reads the raw value and validates it with <c>TryCreate</c>; an invalid value
/// throws a <see cref="ValueObjectJsonException"/> carrying the error (API: a 400 naming the field; message or job: poison).
/// </summary>
/// <typeparam name="TSelf">The value object.</typeparam>
/// <typeparam name="TValue">Its underlying value type.</typeparam>
public abstract class ValueObjectJsonConverter<TSelf, TValue> : StronglyTypedValueJsonConverter<TSelf, TValue>
    where TSelf : struct, IValueObject<TSelf, TValue>
    where TValue : notnull
{
    /// <inheritdoc/>
    protected override TSelf Wrap(TValue value) =>
        TSelf.TryCreate(value, out var result, out var error) ? result : throw new ValueObjectJsonException(error);
}

/// <summary>A value object in JSON is not valid: <see cref="Error"/> says why; System.Text.Json adds the path.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1032:Implement standard exception constructors", Justification = "Always carries the domain error; thrown only by ValueObjectJsonConverter.")]
public sealed class ValueObjectJsonException : JsonException
{
    /// <summary>Creates the exception for <paramref name="error"/>.</summary>
    /// <param name="error">Why the value is not valid.</param>
    public ValueObjectJsonException(DomainError error)
        : base($"The value is not valid ({error?.Code}).")
    {
        ArgumentNullException.ThrowIfNull(error);
        Error = error;
    }

    /// <summary>Gets why the value is not valid; its code is the translation key.</summary>
    public DomainError Error { get; }
}
