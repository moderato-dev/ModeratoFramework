namespace Moderato.Auditing.Primitives;

/// <summary>
/// A typed audit value: a scope parameter or a field value. Stored with its <see cref="Kind"/>, never as translated
/// text; formatted in the reader's culture. Strongly typed IDs convert via their <c>Value</c>, enums via their name.
/// </summary>
public readonly record struct AuditValue
{
    private readonly object? _value;

    private AuditValue(AuditValueKind kind, object value)
    {
        Kind = kind;
        _value = value;
    }

    /// <summary>The type of the value.</summary>
    public AuditValueKind Kind { get; }

    /// <summary>
    /// The value: <see cref="string"/>, <see cref="long"/>, <see cref="decimal"/>, <see cref="bool"/>,
    /// <see cref="Guid"/>, <see cref="DateTimeOffset"/> or <see cref="DateOnly"/>, per <see cref="Kind"/>. Empty text
    /// for <see langword="default"/>.
    /// </summary>
    public object Value => _value ?? string.Empty;

    /// <summary>Text.</summary>
    /// <param name="value">The text.</param>
    /// <returns>The audit value.</returns>
    public static AuditValue FromString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new(AuditValueKind.Text, value);
    }

    /// <summary>A whole number.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The audit value.</returns>
    public static AuditValue FromInt64(long value) => new(AuditValueKind.WholeNumber, value);

    /// <summary>An amount.</summary>
    /// <param name="value">The amount.</param>
    /// <returns>The audit value.</returns>
    public static AuditValue FromDecimal(decimal value) => new(AuditValueKind.Number, value);

    /// <summary>A flag.</summary>
    /// <param name="isTrue">The flag.</param>
    /// <returns>The audit value.</returns>
    public static AuditValue FromBoolean(bool isTrue) => new(AuditValueKind.Flag, isTrue);

    /// <summary>An ID.</summary>
    /// <param name="value">The ID.</param>
    /// <returns>The audit value.</returns>
    public static AuditValue FromGuid(Guid value) => new(AuditValueKind.Identifier, value);

    /// <summary>A moment.</summary>
    /// <param name="value">The moment.</param>
    /// <returns>The audit value.</returns>
    public static AuditValue FromDateTimeOffset(DateTimeOffset value) => new(AuditValueKind.Timestamp, value);

    /// <summary>A calendar date.</summary>
    /// <param name="value">The date.</param>
    /// <returns>The audit value.</returns>
    public static AuditValue FromDateOnly(DateOnly value) => new(AuditValueKind.Date, value);

    /// <summary>Text.</summary>
    /// <param name="value">The text.</param>
    public static implicit operator AuditValue(string value) => FromString(value);

    /// <summary>A whole number (also <see cref="int"/>).</summary>
    /// <param name="value">The number.</param>
    public static implicit operator AuditValue(long value) => FromInt64(value);

    /// <summary>An amount.</summary>
    /// <param name="value">The amount.</param>
    public static implicit operator AuditValue(decimal value) => FromDecimal(value);

    /// <summary>A flag.</summary>
    /// <param name="isTrue">The flag.</param>
    public static implicit operator AuditValue(bool isTrue) => FromBoolean(isTrue);

    /// <summary>An ID.</summary>
    /// <param name="value">The ID.</param>
    public static implicit operator AuditValue(Guid value) => FromGuid(value);

    /// <summary>A moment.</summary>
    /// <param name="value">The moment.</param>
    public static implicit operator AuditValue(DateTimeOffset value) => FromDateTimeOffset(value);

    /// <summary>A calendar date.</summary>
    /// <param name="value">The date.</param>
    public static implicit operator AuditValue(DateOnly value) => FromDateOnly(value);
}
