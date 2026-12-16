namespace Moderato.StronglyTypedValues;

/// <summary>
/// Marks a <c>readonly partial record struct</c> with one positional <c>Value</c> as a strongly typed ID.
/// <c>Moderato.StronglyTypedValues.Generators</c> then implements <see cref="IId{TSelf, TValue}"/> and adds the ID to the assembly's catalog.
/// A <see cref="Guid"/> ID states its <see cref="StronglyTypedValues.GuidKind"/>; other IDs take none. An ID has no validation.
/// </summary>
/// <example><code>
/// [StronglyTypedId] public readonly partial record struct CustomerId(long Value);
/// [StronglyTypedId(GuidKind.SqlServerSequential)] public readonly partial record struct AccountId(Guid Value);
/// </code></example>
[AttributeUsage(AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class StronglyTypedIdAttribute : Attribute
{
    /// <summary>Marks an <see cref="int"/>, <see cref="long"/> or <see cref="string"/> ID.</summary>
    public StronglyTypedIdAttribute()
    {
    }

    /// <summary>Marks a <see cref="Guid"/> ID; the generator adds a <c>New</c> that makes values of <paramref name="guidKind"/>.</summary>
    /// <param name="guidKind">How new values are made.</param>
    public StronglyTypedIdAttribute(GuidKind guidKind) => GuidKind = guidKind;

    /// <summary>Gets how new values of a <see cref="Guid"/> ID are made; <see langword="null"/> for other IDs.</summary>
    public GuidKind? GuidKind { get; }
}
