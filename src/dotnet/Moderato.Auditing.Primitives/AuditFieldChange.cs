namespace Moderato.Auditing.Primitives;

/// <summary>A changed field of an audited entity: the field name is a key (translated on read), values are
/// typed.</summary>
/// <param name="Field">The field key (<c>name</c>).</param>
/// <param name="OldValue">The value before; <see langword="null"/> when it was empty or the entity is new.</param>
/// <param name="NewValue">The value after; <see langword="null"/> when it is empty or the entity is deleted.</param>
public sealed record AuditFieldChange(string Field, AuditValue? OldValue, AuditValue? NewValue)
{
    /// <summary>
    /// Whether the values are left out (personal data, <c>AuditFieldMode.ValueExcluded</c>): only the field is
    /// recorded.
    /// </summary>
    public bool IsValueExcluded { get; private init; }

    /// <summary>The child row the field belongs to; <see langword="null"/> for a field of the entity itself. The field
    /// is then <c>lines.quantity</c>.</summary>
    public AuditChildRow? Row { get; init; }

    /// <summary>A change whose values are left out.</summary>
    /// <param name="field">The field key.</param>
    /// <returns>The change, without values.</returns>
    public static AuditFieldChange ValueExcluded(string field) => new(field, null, null) { IsValueExcluded = true };
}
