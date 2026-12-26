using Moderato.Auditing.Primitives;

namespace Moderato.Auditing;

/// <summary>How a field is audited at <see cref="AuditLevel.Full"/> and above.</summary>
public enum AuditFieldMode
{
    /// <summary>The change with old and new value (default).</summary>
    Recorded,

    /// <summary>Only that the field changed, without values: personal data.</summary>
    ValueExcluded,

    /// <summary>Not at all: technical fields.</summary>
    Ignored,
}
