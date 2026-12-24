namespace Moderato.StronglyTypedValues;

/// <summary>Marks a <c>readonly partial record struct</c> without parameters as a value object over one
/// <typeparamref name="TValue"/> (ADR-0042). Write <c>private static TError? Validate(TValue value)</c> and optionally
/// <c>Normalize</c>, which runs first; the generator adds the rest.</summary>
/// <typeparam name="TValue"><see cref="string"/>, <see cref="int"/>, <see cref="long"/>, <see cref="decimal"/>,
/// <see cref="Guid"/> or <see cref="DateOnly"/>.</typeparam>
[AttributeUsage(AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class ValueObjectAttribute<TValue> : Attribute
    where TValue : notnull;
