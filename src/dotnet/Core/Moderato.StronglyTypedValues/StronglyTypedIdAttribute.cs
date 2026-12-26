namespace Moderato.StronglyTypedValues;

/// <summary>Marks <c>readonly partial record struct CustomerId(long Value)</c> as a strongly typed ID: the generator
/// implements <see cref="IId{TSelf, TValue}"/>. A <see cref="Guid"/> ID states its
/// <see cref="StronglyTypedValues.GuidKind"/>; an ID another module or system assigns names it in <see cref="Owner"/>
/// (ADR-0043).</summary>
[AttributeUsage(AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class StronglyTypedIdAttribute : Attribute
{
    /// <summary>Marks an <see cref="int"/>, <see cref="long"/> or <see cref="string"/> ID.</summary>
    public StronglyTypedIdAttribute()
    {
    }

    /// <summary>
    /// Marks a <see cref="Guid"/> ID; the generator adds a <c>New</c> that makes values of <paramref name="guidKind"/>.
    /// </summary>
    /// <param name="guidKind">How new values are made.</param>
    public StronglyTypedIdAttribute(GuidKind guidKind) => GuidKind = guidKind;

    /// <summary>
    /// Gets how new values of a <see cref="Guid"/> ID are made; <see langword="null"/> for other IDs.
    /// </summary>
    public GuidKind? GuidKind { get; }

    /// <summary>Gets or sets who assigns the ID: another module's name (<c>"reservations"</c>) or a short external
    /// system name (<c>"psp"</c>). Such an ID gets no <c>New</c> and no <see cref="GuidKind"/>, and is never generated
    /// by the database; convert at the module edge with <c>From(other.Value)</c>. <see langword="null"/> for an ID the
    /// module assigns itself.</summary>
    public string? Owner { get; set; }
}
