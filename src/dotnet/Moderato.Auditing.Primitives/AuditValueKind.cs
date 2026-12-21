namespace Moderato.Auditing.Primitives;

/// <summary>
/// The type of an <see cref="AuditValue"/>; it decides how the value is stored and formatted on read.
/// </summary>
public enum AuditValueKind
{
    /// <summary><see cref="string"/>: names, keys, enum names.</summary>
    Text,

    /// <summary><see cref="long"/>: counts, numeric IDs.</summary>
    WholeNumber,

    /// <summary><see cref="decimal"/>: amounts.</summary>
    Number,

    /// <summary><see cref="bool"/>.</summary>
    Flag,

    /// <summary><see cref="Guid"/>: IDs.</summary>
    Identifier,

    /// <summary><see cref="DateTimeOffset"/>: a moment.</summary>
    Timestamp,

    /// <summary><see cref="DateOnly"/>: a calendar date.</summary>
    Date,
}
