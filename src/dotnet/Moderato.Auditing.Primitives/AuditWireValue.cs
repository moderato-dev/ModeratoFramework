using System.Globalization;

namespace Moderato.Auditing.Primitives;

/// <summary>
/// An <see cref="AuditValue"/> on the wire: its kind and its value as invariant text, so every kind round-trips
/// exactly.
/// </summary>
/// <param name="Kind"><c>text</c>, <c>wholeNumber</c>, <c>number</c>, <c>flag</c>, <c>identifier</c>, <c>timestamp</c>
/// or <c>date</c>.</param>
/// <param name="Value">
/// Text as is; whole number and number in invariant culture (<c>7</c>, <c>12.50</c>); flag <c>true</c>/<c>false</c>;
/// identifier as GUID <c>D</c>; timestamp ISO 8601 round-trip (<c>O</c>, with offset); date <c>yyyy-MM-dd</c>.
/// </param>
public sealed record AuditWireValue(string Kind, string Value)
{
    /// <summary>The value kind.</summary>
    /// <example>text</example>
    public string Kind { get; init; } = Kind;

    /// <summary>The value as invariant text.</summary>
    /// <example>Holiday savings</example>
    public string Value { get; init; } = Value;

    /// <summary>The wire form of <paramref name="value"/>.</summary>
    /// <param name="value">The typed value.</param>
    /// <returns>Kind and invariant text.</returns>
    public static AuditWireValue From(AuditValue value) => value.Kind switch
    {
        AuditValueKind.Text => new("text", (string)value.Value),
        AuditValueKind.WholeNumber => new("wholeNumber", ((long)value.Value).ToString(CultureInfo.InvariantCulture)),
        AuditValueKind.Number => new("number", ((decimal)value.Value).ToString(CultureInfo.InvariantCulture)),
        AuditValueKind.Flag => new("flag", (bool)value.Value ? "true" : "false"),
        AuditValueKind.Identifier => new("identifier", ((Guid)value.Value).ToString("D")),
        AuditValueKind.Timestamp => new(
            "timestamp",
            ((DateTimeOffset)value.Value).ToString("O", CultureInfo.InvariantCulture)),
        AuditValueKind.Date => new(
            "date",
            ((DateOnly)value.Value).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        _ => throw new ArgumentOutOfRangeException(nameof(value), value.Kind, "Unknown audit value kind."),
    };

    internal static Dictionary<string, AuditWireValue> From(IReadOnlyDictionary<string, AuditValue> values) =>
        values.ToDictionary(value => value.Key, value => From(value.Value), StringComparer.Ordinal);

    internal static Dictionary<string, AuditValue> ToAuditValues(IReadOnlyDictionary<string, AuditWireValue> values) =>
        values.ToDictionary(value => value.Key, value => value.Value.ToAuditValue(), StringComparer.Ordinal);

    /// <summary>The typed value back.</summary>
    /// <returns>The audit value.</returns>
    /// <exception cref="FormatException">Unknown kind, or a value that does not parse as its kind.</exception>
    public AuditValue ToAuditValue()
    {
        try
        {
            return Kind switch
            {
                "text" => AuditValue.FromString(Value),
                "wholeNumber" => AuditValue.FromInt64(
                    long.Parse(Value, NumberStyles.Integer, CultureInfo.InvariantCulture)),
                "number" => AuditValue.FromDecimal(
                    decimal.Parse(Value, NumberStyles.Number, CultureInfo.InvariantCulture)),
                "flag" => AuditValue.FromBoolean(bool.Parse(Value)),
                "identifier" => AuditValue.FromGuid(Guid.ParseExact(Value, "D")),
                "timestamp" => AuditValue.FromDateTimeOffset(
                    DateTimeOffset.ParseExact(Value, "O", CultureInfo.InvariantCulture, DateTimeStyles.None)),
                "date" => AuditValue.FromDateOnly(
                    DateOnly.ParseExact(Value, "yyyy-MM-dd", CultureInfo.InvariantCulture)),
                _ => throw new FormatException($"'{Kind}' is not an audit value kind."),
            };
        }
        catch (ArgumentNullException exception)
        {
            throw new FormatException($"An audit value of kind '{Kind}' has no value.", exception);
        }
    }
}

/// <summary>A field change on the wire.</summary>
/// <param name="Field">The field key (<c>name</c>), translated on read.</param>
/// <param name="OldValue">The value before; <see langword="null"/> when empty, new, or excluded.</param>
/// <param name="NewValue">The value after; <see langword="null"/> when empty, deleted, or excluded.</param>
/// <param name="IsValueExcluded">Personal data: only the field is recorded, never its values.</param>
public sealed record AuditWireFieldChange(
    string Field,
    AuditWireValue? OldValue,
    AuditWireValue? NewValue,
    bool IsValueExcluded
)
{
    /// <summary>The field key, translated on read.</summary>
    /// <example>name</example>
    public string Field { get; init; } = Field;

    /// <summary>The value before (declared to keep the wire order).</summary>
    public AuditWireValue? OldValue { get; init; } = OldValue;

    /// <summary>The value after (declared to keep the wire order).</summary>
    public AuditWireValue? NewValue { get; init; } = NewValue;

    /// <summary>Personal data: only the field is recorded, never its values.</summary>
    /// <example>false</example>
    public bool IsValueExcluded { get; init; } = IsValueExcluded;

    /// <summary>The child row the field belongs to (an order line); <see langword="null"/> for a field of the entity
    /// itself.</summary>
    public AuditWireChildRow? Row { get; init; }

    /// <summary>The wire form of <paramref name="change"/>.</summary>
    /// <param name="change">The field change.</param>
    /// <returns>The wire change.</returns>
    public static AuditWireFieldChange From(AuditFieldChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return new(change.Field, Wire(change.OldValue), Wire(change.NewValue), change.IsValueExcluded)
        {
            Row = change.Row is { } row ? new(row.Id, AuditWireAction.NameOf(row.Action)) : null,
        };
    }

    /// <summary>The field change back.</summary>
    /// <returns>The field change.</returns>
    public AuditFieldChange ToAuditFieldChange()
    {
        var change = IsValueExcluded
            ? AuditFieldChange.ValueExcluded(Field)
            : new AuditFieldChange(Field, OldValue?.ToAuditValue(), NewValue?.ToAuditValue());
        return change with { Row = Row is { } row ? new(row.Id, AuditWireAction.Parse(row.Action)) : null };
    }

    private static AuditWireValue? Wire(AuditValue? value) =>
        value is { } present ? AuditWireValue.From(present) : null;
}
